using System.Text.Json;
using DevEnv.CommandLib.MCP.Server.Handlers;
using DevEnv.CommandLib.MCP.Server.Models;
using DevEnv.CommandLib.MCP.Server.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace DevEnv.CommandLib.MCP.Server.Tests.Services;

[TestClass]
public sealed class McpServerTests
{
    private static readonly object ConsoleOutputLock = new();

    [TestMethod]
    public void OnlyEnablesExplicitlyAllowListedHandlers()
    {
        var handler = new SafeStatusToolHandler();
        var logger = NullLogger<McpServer>.Instance;

        var disabledServer = new McpServer(logger, [handler], new ConfigurationBuilder().Build());
        using var disabledResponse = CaptureResponse(disabledServer,
            "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\",\"params\":{}}");
        disabledResponse.RootElement.GetProperty("result").GetProperty("tools").GetArrayLength().Should().Be(0);
        using var deniedCallResponse = CaptureResponse(disabledServer,
            "{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"safe_status\",\"arguments\":{}}}");
        deniedCallResponse.RootElement.GetProperty("error").GetProperty("code").GetInt32().Should().Be(-32602);

        var allowedConfiguration = CreateConfiguration("safe_status");
        var enabledServer = new McpServer(logger, [handler], allowedConfiguration);
        using var enabledResponse = CaptureResponse(enabledServer,
            "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\",\"params\":{}}");
        var enabledTools = enabledResponse.RootElement.GetProperty("result").GetProperty("tools");
        enabledTools.GetArrayLength().Should().Be(1);
        enabledTools[0].GetProperty("name").GetString().Should().Be("safe_status");

        var trimmedServer = new McpServer(logger, [handler], CreateConfiguration(" missing_tool, safe_status, safe_status "));
        using var trimmedResponse = CaptureResponse(trimmedServer,
            "{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"tools/list\",\"params\":{}}");
        trimmedResponse.RootElement.GetProperty("result").GetProperty("tools").GetArrayLength().Should().Be(1);

        var caseMismatchServer = new McpServer(logger, [handler], CreateConfiguration("SAFE_STATUS"));
        using var caseMismatchResponse = CaptureResponse(caseMismatchServer,
            "{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/list\",\"params\":{}}");
        caseMismatchResponse.RootElement.GetProperty("result").GetProperty("tools").GetArrayLength().Should().Be(0);
    }

    [TestMethod]
    public void InitializeReturnsRequestedProtocolVersionAndCapabilities()
    {
        var server = CreateEnabledServer(new SafeStatusToolHandler());

        using var response = CaptureResponse(server,
            "{\"jsonrpc\":\"2.0\",\"id\":7,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-03-26\"}}");

        var root = response.RootElement;
        root.GetProperty("jsonrpc").GetString().Should().Be("2.0");
        root.GetProperty("id").GetInt32().Should().Be(7);
        root.GetProperty("result").GetProperty("protocolVersion").GetString().Should().Be("2025-03-26");
        root.GetProperty("result").GetProperty("capabilities").GetProperty("tools").GetProperty("listChanged").GetBoolean().Should().BeFalse();
        root.GetProperty("result").GetProperty("serverInfo").GetProperty("name").GetString().Should().Be("DevEnv.CommandLib.MCP.Server");
    }

    [TestMethod]
    public void PingRespondsAndInitializedNotificationHasNoResponse()
    {
        var server = CreateEnabledServer(new SafeStatusToolHandler());

        using var pingResponse = CaptureResponse(server,
            "{\"jsonrpc\":\"2.0\",\"id\":8,\"method\":\"ping\"}");
        pingResponse.RootElement.GetProperty("result").GetProperty("status").GetString().Should().Be("ok");

        CaptureOutput(server,
            "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}").Should().BeEmpty();
    }

    [TestMethod]
    public void UnknownMethodAndMalformedJsonReturnProtocolErrors()
    {
        var server = CreateEnabledServer(new SafeStatusToolHandler());

        using var unknownMethodResponse = CaptureResponse(server,
            "{\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"not/a-method\"}");
        unknownMethodResponse.RootElement.GetProperty("id").GetInt32().Should().Be(9);
        unknownMethodResponse.RootElement.GetProperty("error").GetProperty("code").GetInt32().Should().Be(-32601);

        using var malformedResponse = CaptureResponse(server, "not-json");
        malformedResponse.RootElement.TryGetProperty("id", out _).Should().BeFalse();
        malformedResponse.RootElement.GetProperty("error").GetProperty("code").GetInt32().Should().Be(-32700);
        malformedResponse.RootElement.GetProperty("error").GetProperty("message").GetString().Should().Be("Parse error");
    }

    [TestMethod]
    public void ToolCallPassesArgumentsAndReturnsHandlerResult()
    {
        var handler = new SafeStatusToolHandler();
        var server = CreateEnabledServer(handler);
        using var cancellationSource = new CancellationTokenSource();
        const string request = "{\"jsonrpc\":\"2.0\",\"id\":10,\"method\":\"tools/call\",\"params\":{\"name\":\"safe_status\",\"arguments\":{\"value\":\"sample\"}}}";

        using var response = CaptureResponse(server, request, cancellationSource.Token);

        var root = response.RootElement;
        root.GetProperty("id").GetInt32().Should().Be(10);
        root.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString().Should().Be("ok");
        root.GetProperty("result").GetProperty("isError").GetBoolean().Should().BeFalse();
        handler.ExecuteCount.Should().Be(1);
        ((JsonElement)handler.ReceivedArguments!["value"]).GetString().Should().Be("sample");
        handler.ReceivedCancellationToken.Should().Be(cancellationSource.Token);
    }

    [TestMethod]
    public void InvalidToolCallParametersAndUnknownToolReturnInvalidParams()
    {
        var server = CreateEnabledServer(new SafeStatusToolHandler());
        var requests = new[]
        {
            "{\"jsonrpc\":\"2.0\",\"id\":11,\"method\":\"tools/call\"}",
            "{\"jsonrpc\":\"2.0\",\"id\":12,\"method\":\"tools/call\",\"params\":{}}",
            "{\"jsonrpc\":\"2.0\",\"id\":13,\"method\":\"tools/call\",\"params\":{\"name\":\"unknown\",\"arguments\":{}}}"
        };

        for (var index = 0; index < requests.Length; index++)
        {
            using var response = CaptureResponse(server, requests[index]);
            response.RootElement.GetProperty("id").GetInt32().Should().Be(index + 11);
            response.RootElement.GetProperty("error").GetProperty("code").GetInt32().Should().Be(-32602);
        }
    }

    [TestMethod]
    public void ToolExecutionExceptionReturnsInternalErrorWithoutLeakingDetails()
    {
        var handler = new SafeStatusToolHandler((_, _) => throw new InvalidOperationException("private failure detail"));
        var server = CreateEnabledServer(handler);

        using var response = CaptureResponse(server,
            "{\"jsonrpc\":\"2.0\",\"id\":14,\"method\":\"tools/call\",\"params\":{\"name\":\"safe_status\",\"arguments\":{}}}");

        response.RootElement.GetProperty("error").GetProperty("code").GetInt32().Should().Be(-32603);
        response.RootElement.GetProperty("error").GetProperty("message").GetString().Should().Be("Internal error");
        response.RootElement.GetRawText().Should().NotContain("private failure detail");
    }

    [TestMethod]
    public void CancelledToolCallReturnsRequestCancelledError()
    {
        var handler = new SafeStatusToolHandler((_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new ToolResult([new ToolContent("text", "unexpected")]));
        });
        var server = CreateEnabledServer(handler);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        using var response = CaptureResponse(server,
            "{\"jsonrpc\":\"2.0\",\"id\":15,\"method\":\"tools/call\",\"params\":{\"name\":\"safe_status\",\"arguments\":{}}}",
            cancellationSource.Token);

        response.RootElement.GetProperty("error").GetProperty("code").GetInt32().Should().Be(-32603);
        response.RootElement.GetProperty("error").GetProperty("message").GetString().Should().Be("Request cancelled");
    }

    [TestMethod]
    public void LoggingSetLevelReturnsEmptyResult()
    {
        var server = CreateEnabledServer(new SafeStatusToolHandler());

        using var response = CaptureResponse(server,
            "{\"jsonrpc\":\"2.0\",\"id\":16,\"method\":\"logging/setLevel\",\"params\":{\"level\":\"debug\"}}");

        response.RootElement.GetProperty("id").GetInt32().Should().Be(16);
        response.RootElement.GetProperty("result").ValueKind.Should().Be(JsonValueKind.Object);
        response.RootElement.GetProperty("result").EnumerateObject().Should().BeEmpty();
    }

    private static IConfiguration CreateConfiguration(string allowedTools) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DEVENV_MCP_ALLOWED_TOOLS"] = allowedTools
            })
            .Build();

    private static McpServer CreateEnabledServer(IMcpToolHandler handler) =>
        new(NullLogger<McpServer>.Instance, [handler], CreateConfiguration("safe_status"));

    private static JsonDocument CaptureResponse(McpServer server, string request, CancellationToken cancellationToken = default) =>
        JsonDocument.Parse(CaptureOutput(server, request, cancellationToken));

    private static string CaptureOutput(McpServer server, string request, CancellationToken cancellationToken = default)
    {
        lock (ConsoleOutputLock)
        {
            var originalOutput = Console.Out;
            using var output = new StringWriter();
            try
            {
                Console.SetOut(output);
                server.ProcessRequestAsync(request, cancellationToken).GetAwaiter().GetResult();
                return output.ToString();
            }
            finally
            {
                Console.SetOut(originalOutput);
            }
        }
    }

    private sealed class SafeStatusToolHandler : IMcpToolHandler
    {
        private readonly Func<Dictionary<string, object>, CancellationToken, Task<ToolResult>> _execute;

        public SafeStatusToolHandler(Func<Dictionary<string, object>, CancellationToken, Task<ToolResult>>? execute = null)
        {
            _execute = execute ?? ((_, _) => Task.FromResult(new ToolResult([new ToolContent("text", "ok")])));
        }

        public int ExecuteCount { get; private set; }
        public Dictionary<string, object>? ReceivedArguments { get; private set; }
        public CancellationToken ReceivedCancellationToken { get; private set; }

        public ToolInfo GetToolInfo() => new(
            "safe_status",
            "Returns a non-sensitive static status.",
            new ToolInputSchema("object", new Dictionary<string, ToolProperty>(), Array.Empty<string>()));

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken = default)
        {
            ExecuteCount++;
            ReceivedArguments = arguments;
            ReceivedCancellationToken = cancellationToken;
            return _execute(arguments, cancellationToken);
        }
    }
}
