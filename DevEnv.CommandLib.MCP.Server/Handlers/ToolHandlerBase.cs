using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.MCP.Server.Models;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.MCP.Server.Handlers;

/// <summary>
/// Base class for MCP tool handlers. Centralises the argument null-check, the
/// exception-to-ToolResult wrapping, and the command execution flow that every
/// handler previously duplicated.
/// </summary>
public abstract class ToolHandlerBase : IMcpToolHandler
{
    protected ToolHandlerBase(ILogger logger, ICommandFactory commandFactory)
    {
        Logger = logger;
        CommandFactory = commandFactory ?? throw new ArgumentNullException(nameof(commandFactory));
    }

    protected ILogger Logger { get; }

    protected ICommandFactory CommandFactory { get; }

    public abstract ToolInfo GetToolInfo();

    /// <summary>Short action phrase used in failure messages, e.g. "add plugin".</summary>
    protected abstract string FailureDescription { get; }

    public async Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken = default)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(arguments);
            return await ExecuteCoreAsync(arguments, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Propagate so the server can answer with a protocol-level cancellation error.
            throw;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error executing {ToolName}", GetToolInfo().Name);
            return ErrorResult($"Failed to {FailureDescription}: {ex.Message}");
        }
    }

    /// <summary>
    /// Tool-specific validation and execution. Thrown exceptions are converted to
    /// error results by <see cref="ExecuteAsync"/>.
    /// </summary>
    protected abstract Task<ToolResult> ExecuteCoreAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken);

    protected async Task<ToolResult> RunCommandAsync<TCommand>(
        CommandStringContext context,
        string successFallback,
        CancellationToken cancellationToken) where TCommand : IDisposableCommand
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandFactory.CanCreate(typeof(TCommand)))
            throw new InvalidOperationException($"Cannot create instance of {typeof(TCommand).Name}. Ensure the command is a non-abstract class implementing IDisposableCommand and has a constructor accepting ILogger?.");
        using var command = CommandFactory.Create(typeof(TCommand), Logger);
        return await RunCommandAsync(command, context, successFallback, cancellationToken);
    }

    /// <summary>
    /// Executes a command with the given context, disposing it afterwards, and converts
    /// its <see cref="IDisposableCommand.Hint"/> (or the fallback) into a success result.
    /// </summary>
    protected async Task<ToolResult> RunCommandAsync(
        IDisposableCommand command,
        CommandStringContext context,
        string successFallback,
        CancellationToken cancellationToken)
    {
        using (command)
        {
            await command.ExecuteAsync(context, cancellationToken);

            var result = command.Hint ?? successFallback;
            Logger.LogInformation("{Result}", result);
            return SuccessResult(result);
        }
    }

    /// <summary>Extracts a required string argument; false when missing or whitespace.</summary>
    protected static bool TryGetRequiredString(Dictionary<string, object> arguments, string key, out string value)
    {
        value = arguments.TryGetValue(key, out var obj) ? obj?.ToString() ?? string.Empty : string.Empty;
        return !string.IsNullOrWhiteSpace(value);
    }

    /// <summary>Returns an error result when the solution file does not exist; otherwise null.</summary>
    protected static ToolResult? ValidateSolutionExists(string solutionPath) =>
        File.Exists(solutionPath)
            ? null
            : ErrorResult($"Solution file not found: {solutionPath}");

    protected static ToolResult SuccessResult(string message) =>
        new(Content: [new ToolContent("text", message)]);

    protected static ToolResult ErrorResult(string errorMessage) =>
        new(Content: [new ToolContent("text", errorMessage)], IsError: true);
}
