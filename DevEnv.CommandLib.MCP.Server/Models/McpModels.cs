using System.Text.Json.Serialization;

namespace DevEnv.CommandLib.MCP.Server.Models;

// MCP Protocol Models
public record McpRequest(
    [property: JsonPropertyName("jsonrpc")] string JsonRpc,
    [property: JsonPropertyName("id")] object? Id,
    [property: JsonPropertyName("method")] string Method,
    [property: JsonPropertyName("params")] object? Params = null
);

public record McpResponse(
    [property: JsonPropertyName("jsonrpc")] string JsonRpc,
    [property: JsonPropertyName("id")] object? Id,
    [property: JsonPropertyName("result")] object? Result = null,
    [property: JsonPropertyName("error")] McpError? Error = null
);

public record McpError(
    [property: JsonPropertyName("code")] int Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("data")] object? Data = null
);

public record McpNotification(
    [property: JsonPropertyName("jsonrpc")] string JsonRpc,
    [property: JsonPropertyName("method")] string Method,
    [property: JsonPropertyName("params")] object? Params = null
);

// Tool-related models
public record ToolInfo(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("inputSchema")] ToolInputSchema InputSchema
);

public record ToolInputSchema(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("properties")] Dictionary<string, ToolProperty> Properties,
    [property: JsonPropertyName("required")] string[] Required
);

public record ToolProperty(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("description")] string Description
);

public record ToolCall(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("arguments")] Dictionary<string, object> Arguments
);

// CRITICAL FIX: Changed to class to allow proper JSON serialization
// Records with positional parameters can cause issues with System.Text.Json
public class ToolResult
{
    [JsonPropertyName("content")]
    public ToolContent[] Content { get; set; } = Array.Empty<ToolContent>();

    [JsonPropertyName("isError")]
    public bool IsError { get; set; }

    public ToolResult() { }

    public ToolResult(ToolContent[] Content, bool IsError = false)
    {
        this.Content = Content;
        this.IsError = IsError;
    }
}

// CRITICAL FIX: Changed to class for proper serialization
public class ToolContent
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "text";

    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;

    public ToolContent() { }

    public ToolContent(string type, string text)
    {
        Type = type;
        Text = text;
    }
}

// Specific parameter models for DevEnv commands
public record AddPluginParams(
    [property: JsonPropertyName("solutionPath")] string SolutionPath,
    [property: JsonPropertyName("pluginName")] string PluginName
);

public record ChangeToNugetReferenceParams(
    [property: JsonPropertyName("solutionPath")] string SolutionPath,
    [property: JsonPropertyName("pluginName")] string PluginName,
    [property: JsonPropertyName("version")] string Version
);

public record NugetToProjectReferenceParams(
    [property: JsonPropertyName("solutionPath")] string SolutionPath,
    [property: JsonPropertyName("pluginName")] string PluginName
);
