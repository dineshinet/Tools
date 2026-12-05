using DevEnv.CommandLib.MCP.Server.Models;

namespace DevEnv.CommandLib.MCP.Server.Handlers;

/// <summary>
/// Represents a single MCP tool exposed by the server.
/// Implementing this interface is the only change required to register a new tool —
/// no modifications to <see cref="Services.McpServer"/> or the DI container template are needed.
/// </summary>
public interface IMcpToolHandler
{
    /// <summary>Returns the MCP tool metadata (name, description, input schema).</summary>
    ToolInfo GetToolInfo();

    /// <summary>Executes the tool with the supplied arguments.</summary>
    Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken = default);
}
