using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DevEnv.CommandLib.MCP.Server.Handlers;
using DevEnv.CommandLib.MCP.Server.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.MCP.Server.Services;

public class McpServer
{
    private readonly ILogger<McpServer> _logger;

    /// <summary>
    /// Tool registry keyed by tool name. Built once at construction from all registered
    /// <see cref="IMcpToolHandler"/> implementations — adding a new tool requires only
    /// implementing <see cref="IMcpToolHandler"/> and registering it in the DI container.
    /// </summary>
    private readonly Dictionary<string, IMcpToolHandler> _toolRegistry;

    /// <summary>
    /// Cached serializer options. <see cref="JsonSerializerOptions"/> is expensive to construct;
    /// re-creating it on every request added measurable overhead per MCP message.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public McpServer(ILogger<McpServer> logger, IEnumerable<IMcpToolHandler> handlers, IConfiguration configuration)
    {
        _logger = logger;
        ArgumentNullException.ThrowIfNull(configuration);

        var allowedToolNames = (configuration["DEVENV_MCP_ALLOWED_TOOLS"] ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);
        var registeredHandlers = handlers.ToArray();
        var registeredTools = registeredHandlers
            .Select(handler => (Handler: handler, Info: handler.GetToolInfo()))
            .ToArray();
        if (registeredTools.Any(item => string.IsNullOrWhiteSpace(item.Info.Name)))
            throw new InvalidOperationException("MCP tool handler names must not be empty.");

        var registeredToolNames = registeredTools
            .Select(item => item.Info.Name)
            .ToHashSet(StringComparer.Ordinal);

        _toolRegistry = registeredTools
            .Where(item => allowedToolNames.Contains(item.Info.Name))
            .ToDictionary(item => item.Info.Name, item => item.Handler, StringComparer.Ordinal);

        foreach (var unapprovedName in registeredToolNames.Except(allowedToolNames, StringComparer.Ordinal))
            _logger.LogWarning("MCP tool {ToolName} is registered but not enabled by DEVENV_MCP_ALLOWED_TOOLS.", unapprovedName);

        foreach (var unknownName in allowedToolNames.Except(registeredToolNames, StringComparer.Ordinal))
            _logger.LogWarning("MCP tool {ToolName} is allow-listed but no handler is registered.", unknownName);

        _logger.LogInformation("McpServer initialised with {ToolCount} tool(s): {Tools}",
            _toolRegistry.Count, string.Join(", ", _toolRegistry.Keys));
        if (_toolRegistry.Count == 0)
            _logger.LogWarning("No MCP tools are enabled; set DEVENV_MCP_ALLOWED_TOOLS only after reviewing the handler's authorization and scope controls.");
    }

    public async Task ProcessRequestAsync(string requestJson, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = JsonSerializer.Deserialize<McpRequest>(requestJson, JsonOptions);
            if (request == null)
            {
                await WriteErrorResponseAsync(null, -32700, "Parse error");
                return;
            }

            McpResponse? response = request.Method switch
            {
                "initialize" => await HandleInitializeAsync(request),
                "notifications/initialized" => HandleInitializedNotification(request),
                "ping" => HandlePing(request),
                "tools/list" => HandleToolsList(request),
                "tools/call" => await HandleToolCallAsync(request, cancellationToken),
                "logging/setLevel" => HandleLoggingSetLevel(request),
                _ => CreateErrorResponse(request.Id, -32601, $"Method not found: {request.Method}")
            };

            if (response != null)
                await WriteResponseAsync(response);
        }
        catch (JsonException)
        {
            await WriteErrorResponseAsync(null, -32700, "Parse error");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process MCP request");
            await WriteErrorResponseAsync(null, -32603, "Internal error");
        }
    }

    private Task<McpResponse> HandleInitializeAsync(McpRequest request)
    {
        string protocolVersion = "2024-11-05";

        try
        {
            if (request.Params != null)
            {
                var paramsJson = JsonSerializer.Serialize(request.Params, JsonOptions);
                var paramsDict = JsonSerializer.Deserialize<Dictionary<string, object>>(paramsJson, JsonOptions);
                if (paramsDict != null && paramsDict.TryGetValue("protocolVersion", out var versionObj))
                    protocolVersion = versionObj.ToString() ?? "2024-11-05";
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not extract protocol version from params, using default");
        }

        _logger.LogInformation("Handling initialize request with protocol version: {ProtocolVersion}", protocolVersion);

        var result = new
        {
            capabilities = new
            {
                tools = new { listChanged = false },
                logging = new { }
            },
            serverInfo = new { name = "DevEnv.CommandLib.MCP.Server", version = "1.0.0" },
            protocolVersion
        };

        _logger.LogInformation("Sending initialize response with protocol version: {ProtocolVersion}", protocolVersion);
        return Task.FromResult(new McpResponse("2.0", request.Id, result));
    }

    private static McpResponse? HandleInitializedNotification(McpRequest _)
    {
        // Notifications have no response per JSON-RPC 2.0 spec.
        return null;
    }

    private static McpResponse HandlePing(McpRequest request) =>
        new("2.0", request.Id, new { status = "ok" });

    private McpResponse HandleToolsList(McpRequest request)
    {
        var tools = _toolRegistry.Values.Select(h => h.GetToolInfo()).ToArray();
        return new McpResponse("2.0", request.Id, new { tools });
    }

    private async Task<McpResponse> HandleToolCallAsync(McpRequest request, CancellationToken cancellationToken)
    {
        try
        {
            if (request.Params == null)
                return CreateErrorResponse(request.Id, -32602, "Invalid params: params is required");

            var paramsJson = JsonSerializer.Serialize(request.Params, JsonOptions);
            var toolCall = JsonSerializer.Deserialize<ToolCall>(paramsJson, JsonOptions);

            if (toolCall == null || string.IsNullOrEmpty(toolCall.Name))
                return CreateErrorResponse(request.Id, -32602, "Invalid params: tool name is required");

            // An unknown tool name is a protocol-level error per the MCP spec, not a tool
            // execution result — clients only surface IsError for tools they know exist.
            if (!_toolRegistry.TryGetValue(toolCall.Name, out var handler))
                return CreateErrorResponse(request.Id, -32602, $"Unknown tool: {toolCall.Name}");

            var result = await handler.ExecuteAsync(toolCall.Arguments, cancellationToken);
            return new McpResponse("2.0", request.Id, result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return CreateErrorResponse(request.Id, -32603, "Request cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MCP tool execution failed");
            return CreateErrorResponse(request.Id, -32603, "Internal error");
        }
    }

    private McpResponse HandleLoggingSetLevel(McpRequest request)
    {
        _logger.LogInformation("Received logging/setLevel request (ignored)");
        return new McpResponse("2.0", request.Id, new { });
    }

    private static McpResponse CreateErrorResponse(object? id, int code, string message) =>
        new("2.0", id, null, new McpError(code, message));

    private async Task WriteResponseAsync(McpResponse response)
    {
        var json = JsonSerializer.Serialize(response, JsonOptions);
        await Console.Out.WriteLineAsync(json);
        await Console.Out.FlushAsync();
    }

    private async Task WriteErrorResponseAsync(object? id, int code, string message)
    {
        await WriteResponseAsync(CreateErrorResponse(id, code, message));
    }
}
