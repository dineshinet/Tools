using Microsoft.Extensions.Logging;
using System.Threading;

namespace DevEnv.CommandLib.Core;

/// <summary>
/// Generic base class for commands supporting parameterized execution, async execution, and logging.
/// Thread-safe execution state management uses the unified state in CommandBase.
/// </summary>
public abstract class CommandBase<T> : CommandBase, IDisposableCommand<T>
{
    private readonly AsyncLocal<CommandStringContext?> _commandStringContext = new();

    protected internal CommandStringContext? CommandStringContext
    {
        get => _commandStringContext.Value;
        private set => _commandStringContext.Value = value;
    }

    protected CommandBase(string defaultHint, bool allowNullParameter = true, ILogger? logger = null)
        : base(defaultHint, allowNullParameter, logger) { }

    // Cached typed interface reference
    private ICommand<T>? _typedCommandImpl;
    private ICommand<T> TypedCommandImpl => _typedCommandImpl ??= this!;

    bool ICommand<T>.CanExecute(T parameter) => CanCoreExecute(parameter);

    /// <summary>
    /// Executes the command with the specified parameter.
    /// Performs an inline <see cref="ICommand{T}.CanExecute"/> check before executing —
    /// this is intentional so callers are not required to check CanExecute separately,
    /// making the command safe to call directly from UI bindings or REPL processors.
    /// </summary>
    public void Execute(T parameter)
    {
        ExecuteAsync(parameter, CancellationToken.None).ConfigureAwait(false).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Asynchronously executes the command with the specified parameter.
    /// Override <see cref="CoreExecuteAsync"/> for truly async operations.
    /// </summary>
    public async Task ExecuteAsync(T parameter, CancellationToken cancellationToken = default)
    {
        await RunWithExecutionGuardAsync(
            () => ExecuteParameterAsync(parameter, cancellationToken),
            $"ExecuteAsync({typeof(T).Name})");
    }

    private async Task ExecuteParameterAsync(T parameter, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await CoreExecuteAsync(parameter, cancellationToken);
        if (string.IsNullOrEmpty(Hint) || Hint == DefaultHint)
            Hint = $"Command {GetType().Name} executed successfully.";
    }

    /// <summary>Executes the command with a parameter parsed from the context.</summary>
    public sealed override void Execute()
    {
        CommandStringContext = null;
        Execute(InitializeAndGetParameter(null));
    }

    protected sealed override bool CanExecute(CommandStringContext? context)
    {
        CommandStringContext = context;
        var parameter = InitializeAndGetParameter(context);
        return CanCoreExecute(parameter);
    }

    protected sealed override void Execute(CommandStringContext? context)
    {
        CommandStringContext = context;
        Execute(InitializeAndGetParameter(context));
    }

    /// <summary>
    /// Initializes and gets the parameter value.
    /// </summary>
    /// <param name="commandContext">The command string context to use during initialization, or null.</param>
    /// <returns>The initialized parameter value.</returns>
    public abstract T InitializeAndGetParameter(CommandStringContext? commandContext);

    /// <summary>
    /// Determines whether the command can execute with the specified parameter.
    /// Calls the base parameterless CanCoreExecute which resets hint to default.
    /// </summary>
    protected virtual bool CanCoreExecute(T parameter) => CanCoreExecute();

    /// <summary>Core logic for executing the command with the specified parameter.</summary>
    protected abstract Task CoreExecuteAsync(T parameter, CancellationToken cancellationToken = default);
}
