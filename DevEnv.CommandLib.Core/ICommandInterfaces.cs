using System.Collections.Specialized;
using System.ComponentModel;

namespace DevEnv.CommandLib.Core
{
    /// <summary>
    /// Interface for objects that provide a user-facing hint message and notify property changes.
    /// Serves as the root of the command interface hierarchy.
    /// </summary>
    public interface IWithHint : INotifyPropertyChanged
    {
        /// <summary>
        /// Gets the current hint message describing the command's state or last result.
        /// </summary>
        string? Hint { get; }
    }

    /// <summary>
    /// Command interface supporting synchronous and asynchronous execution, with hints and property change notification.
    /// Extends <see cref="System.Windows.Input.ICommand"/> for WPF binding compatibility.
    /// Note: This shadows the WPF ICommand name intentionally — explicit interface implementation
    /// is used in <see cref="CommandBase"/> to resolve the overlap without ambiguity.
    /// </summary>
    public interface ICommand : System.Windows.Input.ICommand, IWithHint
    {
        /// <summary>
        /// Determines whether the command can execute in its current state.
        /// </summary>
        bool CanExecute();

        /// <summary>
        /// Executes the command synchronously.
        /// </summary>
        void Execute();

        /// <summary>
        /// Executes the command asynchronously with cancellation support.
        /// </summary>
        Task ExecuteAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Executes the command asynchronously with an untyped parameter and cancellation support.
        /// </summary>
        Task ExecuteAsync(object? parameter, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Generic command interface supporting strongly-typed parameterized execution.
    /// </summary>
    public interface ICommand<T> : ICommand
    {
        /// <summary>
        /// Determines whether the command can execute with the specified parameter.
        /// </summary>
        /// <param name="parameter">The parameter to evaluate.</param>
        /// <returns><see langword="true"/> if the command can execute; otherwise, <see langword="false"/>.</returns>
        bool CanExecute(T parameter);

        /// <summary>
        /// Executes the command with the specified parameter.
        /// </summary>
        /// <param name="parameter">The parameter supplied to the command.</param>
        void Execute(T parameter);

        /// <summary>
        /// Executes the command asynchronously using the specified parameter.
        /// </summary>
        /// <param name="parameter">The parameter used to execute the command.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the asynchronous operation.</param>
        /// <returns>A task that represents the asynchronous operation.</returns>
        Task ExecuteAsync(T parameter, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Disposable command interface combining <see cref="ICommand"/> with synchronous and
    /// asynchronous disposal support, plus a typed <see cref="CommandStringContext"/> execution path.
    /// The context overload is the preferred entry point for REPL and MCP callers — it avoids
    /// WPF interface casts and routes through the full typed async pipeline.
    /// </summary>
    public interface IDisposableCommand : ICommand, IDisposable, IAsyncDisposable
    {
        /// <summary>
        /// Executes the command using parameters parsed from the supplied context.
        /// Preferred over the WPF <c>Execute(object?)</c> for non-UI callers.
        /// </summary>
        /// <param name="context">The command context used to initialize the parameter.</param>
        void Execute(CommandStringContext? context);
    }

    /// <summary>
    /// Disposable generic command interface combining <see cref="ICommand{T}"/> with disposal support.
    /// </summary>
    public interface IDisposableCommand<T> : ICommand<T>, IDisposableCommand
    {
        /// <summary>
        /// Initializes and returns the command parameter. Basically a factory method for the parameter type <typeparamref name="T"/> based on the provided <paramref name="commandContext"/>.
        /// </summary>
        /// <param name="commandContext">The command context used to initialize the parameter.</param>
        /// <returns>The initialized parameter value.</returns>
        T InitializeAndGetParameter(CommandStringContext? commandContext);
    }

    /// <summary>
    /// Non-generic marker interface for composite commands.
    /// Allows event subscription and disposal to work correctly across composites
    /// with different generic type parameters, avoiding the <c>CompositeCommandBase&lt;T&gt;</c>
    /// type-parameter constraint that previously broke heterogeneous nested composites.
    /// </summary>
    public interface ICompositeCommand : INotifyCollectionChanged
    {
        /// <summary>
        /// Gets the commands that depend on this command.
        /// </summary>
        IReadOnlyList<IDisposableCommand> DependentCommands { get; }
    }
}
