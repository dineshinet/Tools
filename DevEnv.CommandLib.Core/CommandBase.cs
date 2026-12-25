using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Core
{
    /// <summary>
    /// Base class for commands, supporting property change notification, disposal, async disposal, and async execution.
    /// Execution and disposal state are synchronized so overlapping execution is rejected and cleanup waits for active work.
    /// </summary>
    public abstract class CommandBase : DisposableNotifyingObject, IDisposableCommand
    {
        public event EventHandler? CanExecuteChanged;

        protected bool AllowNullParameter { get; }
        protected string? DefaultHint { get; }
        protected ILogger? Logger { get; }

        /// <summary>
        /// Maximum time to wait for a running command to complete during disposal.
        /// Override in subclasses to adjust for execution-context constraints (e.g., shorter
        /// timeouts for MCP handlers where Claude Code has its own protocol timeout).
        /// </summary>
        protected virtual TimeSpan DisposalTimeout => TimeSpan.FromSeconds(30);

        private readonly object _executionLock = new();
        private readonly SemaphoreSlim _disposeGate = new(1, 1);
        private bool _isExecuting;
        private bool _disposeRequested;
        private TaskCompletionSource<bool>? _executionCompletion;

        public bool IsExecuting
        {
            get { lock (_executionLock) { return _isExecuting; } }
        }

        /// <summary>Acquires the execution gate. Returns true if successfully acquired (was not already executing).</summary>
        internal bool TrySetExecuting()
        {
            lock (_executionLock)
            {
                if (_disposeRequested || IsDisposed)
                    throw new ObjectDisposedException(GetType().FullName);

                if (_isExecuting)
                    return false;

                _isExecuting = true;
                _executionCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            try
            {
                RaiseCanExecuteChanged();
            }
            catch
            {
                lock (_executionLock)
                {
                    _isExecuting = false;
                    _executionCompletion?.TrySetResult(true);
                    _executionCompletion = null;
                }
                throw;
            }
            return true;
        }

        /// <summary>Releases the execution gate.</summary>
        internal void ClearExecuting()
        {
            TaskCompletionSource<bool>? completion;
            lock (_executionLock)
            {
                if (!_isExecuting)
                    return;

                _isExecuting = false;
                completion = _executionCompletion;
                _executionCompletion = null;
            }

            try
            {
                RaiseCanExecuteChanged();
            }
            finally
            {
                completion?.TrySetResult(true);
            }
        }

        // Lazy-cached interface reference — avoids repeated self-cast on every access
        // while staying safe during construction (not resolved until first use).
        private ICommand? _commandImpl;
        private ICommand CommandImpl => _commandImpl ??= this!;

        protected CommandBase(string defaultHint, bool allowNullParameter = true, ILogger? logger = null)
        {
            DefaultHint = defaultHint;
            AllowNullParameter = allowNullParameter;
            Logger = logger;
            _hint = DefaultHint;
        }

        private readonly object _hintLock = new();
        private string? _hint;
        public string? Hint
        {
            get { lock (_hintLock) { return _hint; } }
            protected set
            {
                bool changed;
                lock (_hintLock)
                {
                    changed = value != _hint;
                    if (changed) _hint = value;
                }

                if (changed)
                {
                    RaisePropertyChanged(nameof(Hint));
                    if (!string.IsNullOrEmpty(_hint) && Logger?.IsEnabled(LogLevel.Information) == true)
                    {
                        Logger!.LogInformation("Hint Received: {Hint}", _hint);
                    }
                }
            }
        }

        /// <summary>Raises the CanExecuteChanged event.</summary>
        protected virtual void RaiseCanExecuteChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Creates a fallback <see cref="CommandStringContext"/> from a raw string parameter.
        /// Used by the <see cref="System.Windows.Input.ICommand"/> explicit implementations when
        /// the caller passes a plain string instead of a <see cref="CommandStringContext"/>.
        /// </summary>
        private const string FallbackCommandName = "_fallback";

        protected static CommandStringContext CreateFallbackContext(string stringParam)
        {
            var commandString = $"{FallbackCommandName} {CommandConsts.CommandParameterDelimiterChar} {stringParam}";
            return new CommandStringContext(commandString);
        }

        /// <summary>
        /// Executes an async action with unified execution-state guard, cancellation logging, and error logging.
        /// Eliminates the duplicated try/catch/finally pattern across the three <c>ExecuteAsync</c> overloads.
        /// </summary>
        /// <remarks>
        /// Declared <c>private protected</c> — accessible only to <see cref="CommandBase{T}"/> within this assembly.
        /// External-assembly subclasses cannot reuse this guard directly; override <see cref="CommandBase{T}.CoreExecuteAsync"/> instead.
        /// </remarks>
        private protected async Task RunWithExecutionGuardAsync(Func<Task> action, string callerDescription)
        {
            if (!TrySetExecuting())
            {
                throw new InvalidOperationException($"Command {GetType().Name} is already executing.");
            }

            try
            {
                await action();
            }
            catch (OperationCanceledException)
            {
                Hint = $"Command {GetType().Name} execution was cancelled";
            }
            catch (Exception ex)
            {
                Hint = $"Exception in {callerDescription} for {GetType().Name}";
                throw;
            }
            finally
            {
                ClearExecuting();
            }
        }

        bool System.Windows.Input.ICommand.CanExecute(object? parameter)
        {
            if (parameter is CommandStringContext context)
                return CanExecute(context);

            if (parameter is string stringParam && !string.IsNullOrEmpty(stringParam))
                return CommandImpl.CanExecute(CreateFallbackContext(stringParam));

            return CommandImpl.CanExecute();
        }

        void System.Windows.Input.ICommand.Execute(object? parameter)
        {
            if (parameter is CommandStringContext context)
            {
                Execute(context);
                return;
            }

            if (parameter is string stringParam && !string.IsNullOrEmpty(stringParam))
            {
                CommandImpl.Execute(CreateFallbackContext(stringParam));
                return;
            }

            if (parameter is not null)
            {
                Logger?.LogWarning(
                    "Parameter type mismatch in ICommand.Execute(object?): {ParameterType}. Executing default implementation.",
                    parameter.GetType());
            }

            CommandImpl.Execute();
        }

        async Task ICommand.ExecuteAsync(object? parameter, CancellationToken cancellationToken)
        {
            await ExecuteWithObjectParameterAsync(parameter, cancellationToken);
        }

        /// <summary>
        /// Override point for object-parameter async execution. <see cref="CommandBase{T}"/> overrides
        /// this to parse the object into T and call <see cref="CommandBase{T}.ExecuteAsync(T,CancellationToken)"/>
        /// directly, avoiding the double-gate-acquisition that occurs when routing through
        /// the synchronous <see cref="System.Windows.Input.ICommand.Execute(object?)"/> path.
        /// </summary>
        protected virtual Task ExecuteWithObjectParameterAsync(object? parameter, CancellationToken cancellationToken)
        {
            return RunWithExecutionGuardAsync(
                () => Task.Run(() => CommandImpl.Execute(parameter), cancellationToken),
                "ExecuteAsync(object?)");
        }

        
        /// <summary>
        /// Parameterless can-execute check. Resets hint to default and returns true.
        /// Subclasses that need real validation should override CanCoreExecute in CommandBase&lt;T&gt;.
        /// </summary>
        bool ICommand.CanExecute() => CanCoreExecute();

        /// <summary>
        /// Core parameterless can-execute logic. Separated from hint reset so composites
        /// don't inadvertently overwrite child-set hints during validation chains.
        /// </summary>
        internal virtual bool CanCoreExecute()
        {
            Hint = DefaultHint;
            return true;
        }

        /// <summary>Synchronously executes the command.</summary>
        public abstract void Execute();       

        /// <summary>
        /// Asynchronously executes the command with cancellation support.
        /// <see cref="CommandBase{T}"/> overrides <see cref="ExecuteWithoutParameterAsync"/> to use
        /// the full typed pipeline, avoiding the double-gate-acquisition that occurs when the base
        /// implementation routes through the synchronous <see cref="Execute()"/> path.
        /// </summary>
        public async Task ExecuteAsync(CancellationToken cancellationToken = default)
        {
            await ExecuteWithoutParameterAsync(cancellationToken);
        }

        /// <summary>
        /// Override point for parameterless async execution. <see cref="CommandBase{T}"/> overrides
        /// this to call <see cref="CommandBase{T}.ExecuteAsync(T,CancellationToken)"/> directly,
        /// avoiding double-gate-acquisition through the synchronous Execute() path.
        /// </summary>
        protected virtual Task ExecuteWithoutParameterAsync(CancellationToken cancellationToken)
        {
            return RunWithExecutionGuardAsync(
                () => Task.Run(() => CommandImpl.Execute(), cancellationToken),
                "ExecuteAsync()");
        }

        void IDisposableCommand.Execute(CommandStringContext? context)
        {
            Execute(context);
        }

        protected abstract bool CanExecute(CommandStringContext? context);
        protected abstract void Execute(CommandStringContext? context);

        /// <summary>Extension point for asynchronous disposal work.</summary>
        protected virtual ValueTask DisposeAsyncCore() => new ValueTask();

        /// <summary>Releases resources owned by the command after execution has stopped.</summary>
        protected virtual void DisposeCommandResources() { }

        /// <summary>Asynchronously releases resources owned by the command after execution has stopped.</summary>
        protected virtual ValueTask DisposeCommandResourcesAsync()
        {
            DisposeCommandResources();
            return new ValueTask();
        }

        /// <summary>Asynchronously disposes the command, waiting for execution to complete if necessary.</summary>
        public async ValueTask DisposeAsync()
        {
            if (IsDisposed) return;

            if (!await _disposeGate.WaitAsync(DisposalTimeout).ConfigureAwait(false))
                throw CreateDisposalTimeoutException();

            try
            {
                if (IsDisposed) return;

                var completion = RequestDisposalAndGetExecutionCompletion();
                await WaitForExecutionAsync(completion).ConfigureAwait(false);

                try
                {
                    List<Exception>? exceptions = null;
                    try
                    {
                        await DisposeAsyncCore().ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        (exceptions ??= new List<Exception>()).Add(ex);
                    }

                    try
                    {
                        await DisposeCommandResourcesAsync().ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        (exceptions ??= new List<Exception>()).Add(ex);
                    }

                    if (exceptions != null)
                        throw new AggregateException("Command disposal failed.", exceptions);
                }
                finally
                {
                    CompleteDisposal();
                }
            }
            finally
            {
                _disposeGate.Release();
            }
        }

        /// <summary>Disposes the command, waiting for execution to complete if necessary.</summary>
        protected sealed override void Dispose(bool disposing)
        {
            if (!disposing)
            {
                base.Dispose(disposing);
                return;
            }

            if (IsDisposed) return;
            if (!_disposeGate.Wait(DisposalTimeout))
                throw CreateDisposalTimeoutException();

            try
            {
                if (IsDisposed) return;

                var completion = RequestDisposalAndGetExecutionCompletion();
                if (completion != null && !completion.Task.Wait(DisposalTimeout))
                    throw CreateDisposalTimeoutException();

                try
                {
                    DisposeCommandResources();
                }
                finally
                {
                    CompleteDisposal();
                }
            }
            finally
            {
                _disposeGate.Release();
            }
        }

        private TaskCompletionSource<bool>? RequestDisposalAndGetExecutionCompletion()
        {
            lock (_executionLock)
            {
                _disposeRequested = true;
                return _executionCompletion;
            }
        }

        private async Task WaitForExecutionAsync(TaskCompletionSource<bool>? completion)
        {
            if (completion == null)
                return;

            var completed = await Task.WhenAny(completion.Task, Task.Delay(DisposalTimeout)).ConfigureAwait(false);
            if (completed != completion.Task)
                throw CreateDisposalTimeoutException();

            await completion.Task.ConfigureAwait(false);
        }

        private TimeoutException CreateDisposalTimeoutException()
        {
            Logger?.LogWarning("Command {CommandName} disposal timed out after {Timeout} seconds",
                GetType().Name, DisposalTimeout.TotalSeconds);
            return new TimeoutException($"Command {GetType().Name} could not be disposed within {DisposalTimeout.TotalSeconds} seconds.");
        }

        private void CompleteDisposal()
        {
            CanExecuteChanged = null;
            lock (_hintLock) _hint = null;
            base.Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
