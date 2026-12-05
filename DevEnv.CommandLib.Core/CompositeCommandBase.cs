using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Core
{
    /// <summary>
    /// Composite command base class supporting execution of multiple commands in sequence or parallel,
    /// with logging and error handling. Implements <see cref="ICompositeCommand"/> so that nested
    /// composites with different generic type parameters are correctly recognised during event
    /// subscription and disposal — fixing the prior <c>CompositeCommandBase&lt;T&gt;</c> type-parameter
    /// constraint that caused heterogeneous composites to miss <c>CollectionChanged</c> propagation.
    /// </summary>
    public abstract class CompositeCommandBase<T> : CommandBase<T>, ICompositeCommand
    {
        private readonly bool _executeInParallel;
        private readonly bool _stopOnFirstError;
        private readonly List<IDisposableCommand> _disposableCommands = [];

        public event NotifyCollectionChangedEventHandler? CollectionChanged;

        /// <summary>
        /// Gets a read-only view of the dependent commands for use by derived composites.
        /// </summary>
        public IReadOnlyList<IDisposableCommand> DependentCommands => _disposableCommands.AsReadOnly();

        /// <summary>Initializes a new instance for internal use by builders (sequential, stop-on-error).</summary>
        internal CompositeCommandBase(string defaultHint, ILogger? logger = null, params IDisposableCommand[] dependentCommands)
            : this(defaultHint, dependentCommands, executeInParallel: false, stopOnFirstError: true, logger: logger) { }

        /// <summary>Initializes a new instance with explicit execution options.</summary>
        public CompositeCommandBase(string defaultHint, IDisposableCommand[] dependentCommands, bool executeInParallel, bool stopOnFirstError, ILogger? logger = null)
            : base(defaultHint, allowNullParameter: true, logger: logger)
        {
            if (dependentCommands is null)
                throw new ArgumentNullException(nameof(dependentCommands));

            _executeInParallel = executeInParallel;
            _stopOnFirstError = stopOnFirstError;

            var hasValid = false;
            foreach (var cmd in dependentCommands)
            {
                if (cmd is null)
                    continue;

                _disposableCommands.Add(cmd);
                SubscribeToEvents(cmd);
                hasValid = true;
            }

            if (hasValid)
            {
                OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, _disposableCommands.ToList()));
            }
        }

        protected virtual void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
        {
            CollectionChanged?.Invoke(this, e);
        }

        private void DependentCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            e.OldItems?.Cast<CommandBase>().ToList().ForEach(UnsubscribeFromEvents);
            e.NewItems?.Cast<CommandBase>().ToList().ForEach(SubscribeToEvents);
            OnCollectionChanged(e);
        }

        /// <summary>
        /// Subscribes to events from a direct child command.
        /// Uses <see cref="ICompositeCommand"/> instead of the generic <c>CompositeCommandBase&lt;T&gt;</c>
        /// so that nested composites with a different type parameter are also correctly subscribed.
        /// </summary>
        private void SubscribeToEvents(IDisposableCommand command)
        {
            if (command is ICompositeCommand compositeCmd)
            {
                compositeCmd.CollectionChanged -= DependentCollectionChanged;
                compositeCmd.CollectionChanged += DependentCollectionChanged;
            }

            command.CanExecuteChanged -= DependentCanExecuteChanged;
            command.CanExecuteChanged += DependentCanExecuteChanged;
            command.PropertyChanged -= DependentPropertyChanged;
            command.PropertyChanged += DependentPropertyChanged;
        }

        private void UnsubscribeFromEvents(IDisposableCommand command)
        {
            if (command is ICompositeCommand compositeCmd)
            {
                compositeCmd.CollectionChanged -= DependentCollectionChanged;
            }

            command.CanExecuteChanged -= DependentCanExecuteChanged;
            command.PropertyChanged -= DependentPropertyChanged;
        }

        private void DependentPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is not (null or nameof(IWithHint.Hint)))
                return;

            if (sender is IWithHint withHintCmd)
                Hint = withHintCmd.Hint;
        }

        private void DependentCanExecuteChanged(object? sender, EventArgs e)
        {
            RaiseCanExecuteChanged();
        }

        public int CommandCount => _disposableCommands.Count;
        public bool ExecutesInParallel => _executeInParallel;
        public bool StopsOnFirstError => _stopOnFirstError;

        protected sealed override bool CanCoreExecute(T parameter)
        {
            if (_disposableCommands is not { Count: > 0 })
            {
                Hint = "No commands to execute.";
                return false;
            }

            foreach (var command in _disposableCommands)
            {
                T cmdSpecificParameter = default!;
                if (CommandStringContext is not null && command is CommandBase<T> typedCmdBase)
                    cmdSpecificParameter = typedCmdBase.InitializeAndGetParameter(CommandStringContext);

                bool canExecute = command is ICommand<T> typedCommand
                    ? typedCommand.CanExecute(cmdSpecificParameter ?? parameter)
                    : ((System.Windows.Input.ICommand)command).CanExecute(cmdSpecificParameter ?? (object?)parameter);

                if (!canExecute)
                    return false;
            }

            return base.CanCoreExecute(parameter);
        }


        /// <summary>
        /// Synchronous execution path — used by <see cref="CommandBase{T}.Execute(T)"/>.
        /// For parallel execution from async callers, prefer <see cref="ExecuteAsync(T, CancellationToken)"/>
        /// which calls <see cref="CoreExecuteAsync"/> and uses <c>await Task.WhenAll</c>.
        /// </summary>
        protected sealed override async Task CoreExecuteAsync(T parameter, CancellationToken cancellationToken = default)
        {
            Debug.Assert(_disposableCommands is { Count: > 0 }, "CoreExecute should not be called with empty commands — CanCoreExecute guards this.");

            List<string> executedCommands;
            List<Exception> errors;

            try
            {
                if (_executeInParallel)
                {
                    (executedCommands, errors) = await ExecuteCommandsInParallelAsync(parameter, cancellationToken);
                }
                else
                {
                    executedCommands = [];
                    errors = [];
                    ExecuteCommandsSequentially(parameter, executedCommands, errors, CancellationToken.None);
                }

                SetResultHint(executedCommands, errors);
            }
            catch (Exception ex)
            {
                Hint = $"Failed to execute commands. Error: {ex.Message}";
                throw;
            }

            ThrowIfErrors(errors);
            LogWarnings(errors);
        }

        private void SetResultHint(List<string> executedCommands, List<Exception> errors)
        {
            if (errors.Count == 0)
                Hint = $"Successfully executed {executedCommands.Count} commands: {string.Join(", ", executedCommands)}";
            else if (!_stopOnFirstError)
                Hint = $"Executed {executedCommands.Count - errors.Count}/{executedCommands.Count} commands successfully. {errors.Count} failed.";
        }

        private void ThrowIfErrors(List<Exception> errors)
        {
            if (errors.Count > 0 && _stopOnFirstError)
                throw new AggregateException($"Command execution failed: {errors[0].Message}", errors);
        }

        private void LogWarnings(List<Exception> errors)
        {
            if (errors.Count > 0)
            {
                Logger?.LogWarning("{ErrorCount} commands failed during execution", errors.Count);
                foreach (var error in errors)
                    Logger?.LogWarning("  - {ErrorMessage}", error.Message);
            }
        }

        private void ExecuteCommandsSequentially(T parameter, List<string> executedCommands, List<Exception> errors, CancellationToken cancellationToken = default)
        {
            foreach (var command in _disposableCommands)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    ExecuteSingleCommand(command as CommandBase, parameter);
                }
                catch (Exception ex)
                {
                    errors.Add(ex);
                    executedCommands.Add($"{command.GetType().Name} (FAILED)");
                    if (_stopOnFirstError) break;
                }
            }
        }

        private void ExecuteSingleCommand(IDisposableCommand command, T parameter)
        {
            if (command is ICommand<T> typedCommand && command is CommandBase<T> typedCmdBase)
            {
                var cmdParameter = ResolveChildParameter(typedCmdBase, parameter);
                typedCommand.Execute(cmdParameter);
            }
            else
            {
                ((ICommand)command).Execute(parameter);
            }
        }

        private async Task ExecuteSingleCommandAsync(IDisposableCommand command, T parameter, CancellationToken cancellationToken)
        {
            if (command is ICommand<T> typedCommand && command is CommandBase<T> typedCmdBase)
            {
                var cmdParameter = ResolveChildParameter(typedCmdBase, parameter);
                await typedCommand.ExecuteAsync(cmdParameter, cancellationToken);
            }
            else
            {
                await command.ExecuteAsync(parameter, cancellationToken);
            }
        }

        private T ResolveChildParameter(CommandBase<T> childCommand, T parentParameter) =>
            childCommand.InitializeAndGetParameter(CommandStringContext) ?? parentParameter;

        /// <summary>Non-blocking parallel execution used by the <see cref="CoreExecuteAsync"/> path.</summary>
        private async Task<(List<string>, List<Exception>)> ExecuteCommandsInParallelAsync(T parameter, CancellationToken cancellationToken)
        {
            Debug.Assert(_disposableCommands is { Count: > 0 });

            var executedCommands = new ConcurrentBag<string>();
            var errors = new ConcurrentBag<Exception>();

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var linkedToken = cts.Token;

            var tasks = _disposableCommands
                .Select(async command =>
                {
                    linkedToken.ThrowIfCancellationRequested();
                    try
                    {
                        await ExecuteSingleCommandAsync(command, parameter, linkedToken).ConfigureAwait(false);
                        executedCommands.Add(command.GetType().Name);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        errors.Add(ex);
                        executedCommands.Add($"{command.GetType().Name} (FAILED)");
                        if (_stopOnFirstError) { cts.Cancel(); }
                    }
                }).ToArray();

            try { await Task.WhenAll(tasks); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
            catch (Exception ex) when (!_stopOnFirstError)
            {
                // Parent cancellation must propagate rather than return partial results silently.
                cancellationToken.ThrowIfCancellationRequested();

                // Per-command failures are already captured in `errors` inside each task;
                // anything else surfacing here is unexpected and must not be discarded.
                if (ex is not OperationCanceledException)
                    errors.Add(ex);
            }

            return ([.. executedCommands], [.. errors]);
        }

       

        /// <summary>Disposes the composite command and all dependent commands after execution completes.</summary>
        protected override void DisposeCommandResources()
        {
            var (commandsToDispose, exceptions) = DetachAndClearCommands();

            foreach (var command in commandsToDispose)
            {
                try
                {
                    command.Dispose();
                }
                catch (Exception ex)
                {
                    exceptions.Add(ex);
                }
            }

            if (exceptions.Count > 0)
                throw new AggregateException("One or more child commands failed to dispose.", exceptions);
        }

        /// <summary>Asynchronously disposes child commands after composite execution completes.</summary>
        protected override async ValueTask DisposeCommandResourcesAsync()
        {
            var (commandsToDispose, exceptions) = DetachAndClearCommands();

            foreach (var command in commandsToDispose)
            {
                try
                {
                    await command.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    exceptions.Add(ex);
                }
            }

            if (exceptions.Count > 0)
                throw new AggregateException("One or more child commands failed to dispose.", exceptions);
        }

        private (IDisposableCommand[] Commands, List<Exception> Exceptions) DetachAndClearCommands()
        {
            var commands = _disposableCommands.Where(command => command is not null).ToArray();
            var exceptions = new List<Exception>();
            foreach (var command in commands)
                UnsubscribeFromEvents(command);

            try
            {
                OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
            }
            catch (Exception ex)
            {
                exceptions.Add(ex);
            }
            finally
            {
                _disposableCommands.Clear();
                CollectionChanged = null;
            }

            return (commands, exceptions);
        }
    }
}
