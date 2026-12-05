using System.Collections.Specialized;
using System.ComponentModel;
using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.Tests.Infrastructure;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Tests.Commands
{
    /// <summary>
    /// Comprehensive test suite for all classes in CommandBase.cs.
    /// Covers CommandStringContext, CommandBase, CommandBase&lt;T&gt;, CompositeCommandBase&lt;T&gt;,
    /// RelatedStringParameterCommand, and all builder classes.
    /// </summary>
    [TestClass]
    public class CommandBaseTests : TestBase
    {
        private MockCommand _command = null!;
        private TestLogger _testLogger = null!;

        [TestInitialize]
        public override void TestInitialize()
        {
            base.TestInitialize();
            _testLogger = new TestLogger();
            _command = new MockCommand("Test command", _testLogger);
        }

        [TestCleanup]
        public override void TestCleanup()
        {
            _command?.Dispose();
            base.TestCleanup();
        }

        #region CommandStringContext Tests

        [TestMethod]
        public void CommandStringContext_Constructor_WithNullOrWhitespace_ThrowsArgumentException()
        {
            var action1 = () => new CommandStringContext(null!);
            action1.Should().Throw<ArgumentException>();

            var action2 = () => new CommandStringContext("   ");
            action2.Should().Throw<ArgumentException>();
        }

        [TestMethod]
        public void CommandStringContext_UserFriendlyCommand_WithEmptyCommandParts_ReturnsEmptyString()
        {
            var context = new CommandStringContext("  |  |  ");

            context.UserFriendlyCommand.Should().Be("");
            context.CommandParameters.Should().BeEmpty();
        }

        [TestMethod]
        public void CommandStringContext_CommandParameters_WithSingleCommand_ReturnsEmptyList()
        {
            var context = new CommandStringContext("singlecommand");

            context.UserFriendlyCommand.Should().Be("singlecommand");
            context.CommandParameters.Should().BeEmpty();
        }

        [TestMethod]
        public void CommandStringContext_WithMixedWhitespaceAndContent_ParsesCorrectly()
        {
            var context = new CommandStringContext(" command |   | param1 |  | param2 |   ");

            context.UserFriendlyCommand.Should().Be("command");
            context.CommandParameters.Should().ContainInOrder("param1", "param2");
        }

        [TestMethod]
        public void CommandStringContext_GetCommandString_ReturnsJoinedParts()
        {
            var context = new CommandStringContext("command | param1 | param2");

            var result = context.GetCommandString();

            result.Should().Contain("command");
            result.Should().Contain("param1");
            result.Should().Contain("param2");
        }

        #endregion

        #region CommandBase Constructor Tests

        [TestMethod]
        public void Constructor_WithValidParameters_SetsPropertiesCorrectly()
        {
            var command = new MockCommand("Test hint", Logger);

            command.Hint.Should().Be("Test hint");
            command.IsExecuting.Should().BeFalse();
        }

        [TestMethod]
        public void Constructor_WithNullLogger_CreatesCommandSuccessfully()
        {
            var command = new MockCommand("Test hint", null);

            command.Hint.Should().Be("Test hint");
            command.Execute("test");
            command.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void Execute_WithAllowNullParameterFalseAndNullParameter_ExecutesSuccessfully()
        {
            var command = new NullRestrictedCommand("Test hint", _testLogger);

            var action = () => command.Execute(null);
            action.Should().NotThrow();
            command.Hint.Should().Contain("executed successfully");
        }

        #endregion

        #region CommandBase Hint Property Tests

        [TestMethod]
        public void Hint_WhenSetToSameValue_DoesNotRaisePropertyChanged()
        {
            var command = new PublicHintCommand("Test hint", _testLogger);
            var eventRaised = false;
            command.PropertyChanged += (s, e) => eventRaised = true;

            command.SetHint("Test hint"); // Same value

            eventRaised.Should().BeFalse();
        }

        [TestMethod]
        public void Hint_WhenSetToDifferentValue_RaisesPropertyChanged()
        {
            var command = new PublicHintCommand("Initial", _testLogger);
            var changeCount = 0;
            command.PropertyChanged += (s, e) => changeCount++;

            command.SetHint("Initial"); // Same — no raise
            command.SetHint("Different"); // Different — raise

            changeCount.Should().Be(1);
        }

        [TestMethod]
        public void Hint_WhenSetToEmpty_DoesNotLogInformation()
        {
            var command = new PublicHintCommand("Test hint", _testLogger);
            _testLogger.Clear();

            command.SetHint("");

            _testLogger.HasLogEntry(LogLevel.Information, "Hint Received").Should().BeFalse();
        }

        [TestMethod]
        public void Hint_WhenSetToNull_DoesNotLogInformation()
        {
            var command = new PublicHintCommand("Test hint", _testLogger);
            _testLogger.Clear();

            command.SetHint(null);

            _testLogger.HasLogEntry(LogLevel.Information, "Hint Received").Should().BeFalse();
        }

        [TestMethod]
        public void Hint_WhenSetToNonEmpty_LogsInformation()
        {
            var command = new MockCommand("Test", _testLogger);

            command.Execute("test");

            _testLogger.HasLogEntry(LogLevel.Information, "Hint Received").Should().BeTrue();
        }

        #endregion

        #region CommandBase Execute Tests

        [TestMethod]
        public void Execute_WithValidParameter_ExecutesSuccessfully()
        {
            _command.Execute("test parameter");

            _command.WasExecuted.Should().BeTrue();
            _command.LastParameter.Should().Be("test parameter");
            _command.Hint.Should().Contain("executed successfully");
        }

        [TestMethod]
        public void Execute_WithNullParameter_ExecutesWhenAllowed()
        {
            _command.Execute(null);

            _command.WasExecuted.Should().BeTrue();
            _command.LastParameter.Should().BeNull();
        }

        [TestMethod]
        public void Execute_WithDefaultParameter_ExecutesWhenAllowed()
        {
            _command.Execute(default(string));

            _command.WasExecuted.Should().BeTrue();
            _command.LastParameter.Should().BeNull();
        }

        [TestMethod]
        public void Execute_WithAllowNullParameterFalseAndDefaultParameter_ExecutesSuccessfully()
        {
            var command = new NullRestrictedCommand("Test", _testLogger);

            var action = () => command.Execute(default(string));
            action.Should().NotThrow();
            command.Hint.Should().Contain("executed successfully");
        }

        [TestMethod]
        public void Execute_WhenCommandThrows_PropagatesException()
        {
            _command.ShouldThrow = true;
            _command.ExceptionToThrow = new InvalidOperationException("Test exception");

            var action = () => _command.Execute("test");
            action.Should().Throw<InvalidOperationException>().WithMessage("Test exception");
        }

        [TestMethod]
        public void Execute_WhenCanExecuteReturnsFalse_StillExecutes()
        {
            _command.ShouldFailCanExecute = true;

            _command.Execute("test");

            _command.WasExecuted.Should().BeTrue();
            _command.Hint.Should().Be("Mock command executed successfully with parameter: test");
        }

        [TestMethod]
        public void Execute_WhenCanExecuteReturnsFalse_UsesExecutionSuccessHint()
        {
            var command = new CustomCanExecuteHintCommand("Default hint", _testLogger);

            command.Execute("test");

            command.WasExecuted.Should().BeTrue();
            command.Hint.Should().Be("Command CustomCanExecuteHintCommand executed successfully.");
        }

        [TestMethod]
        public void Execute_WhenCoreExecuteSetsSpecificHint_PreservesSpecificHint()
        {
            var command = new SpecificExecuteHintCommand("Default hint", _testLogger);

            command.Execute("test");

            command.WasExecuted.Should().BeTrue();
            command.Hint.Should().Be("Specific execute success");
        }

        [TestMethod]
        public void Execute_WhenCoreExecuteDoesNotSetHint_SetsGenericSuccessMessage()
        {
            var command = new NoHintSettingCommand("Test", _testLogger);

            command.Execute("test");

            command.WasExecuted.Should().BeTrue();
            command.Hint.Should().Contain("executed successfully");
        }

        [TestMethod]
        public void Execute_WhenCoreExecuteKeepsDefaultHint_SetsGenericSuccessMessage()
        {
            var command = new KeepsDefaultHintCommand("Default", _testLogger);

            command.Execute("test");

            command.WasExecuted.Should().BeTrue();
            command.Hint.Should().Contain("executed successfully");
        }

        [TestMethod]
        public void Execute_DefaultImplementation_CallsParameterlessVersion()
        {
            ((ICommand)_command).Execute();

            _command.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void Execute_WithCommandStringContext_ParsesParametersCorrectly()
        {
            var context = CreateCommandContext("command | param1 | param2");

            ((System.Windows.Input.ICommand)_command).Execute(context);

            _command.WasExecuted.Should().BeTrue();
            _command.LastParameter.Should().Be("param1 param2");
        }

        [TestMethod]
        public void Execute_WithIntDefaultAndAllowNullTrue_Executes()
        {
            var command = new IntParameterCommand("Test", true, _testLogger);

            command.Execute(0); // 0 is default for int

            command.WasExecuted.Should().BeTrue();
            command.LastParameter.Should().Be(0);
        }

        #endregion

        #region CommandBase CanExecute Tests

        [TestMethod]
        public void CanExecute_WithValidParameter_ReturnsTrue()
        {
            var result = ((ICommand<string?>)_command).CanExecute("test parameter");

            result.Should().BeTrue();
        }

        [TestMethod]
        public void CanExecute_WhenShouldFail_ReturnsFalse()
        {
            _command.ShouldFailCanExecute = true;

            var result = ((ICommand<string?>)_command).CanExecute("test");

            result.Should().BeFalse();
        }

        [TestMethod]
        public void CanExecute_WithCommandStringContext_ReturnsTrue()
        {
            var context = CreateCommandContext("command | param1");

            var result = ((System.Windows.Input.ICommand)_command).CanExecute(context);

            result.Should().BeTrue();
        }

        [TestMethod]
        public void CanExecute_WithoutParameter_SetsDefaultHint()
        {
            _command.SetHintDirectly("Changed hint");

            var result = ((ICommand)_command).CanExecute();

            result.Should().BeTrue();
            _command.Hint.Should().Be("Test command");
        }

        #endregion

        #region CommandBase System.Windows.Input.ICommand Tests

        [TestMethod]
        public void SystemICommand_CanExecute_WithStringParameter_CreatesDummyContext()
        {
            var result = ((System.Windows.Input.ICommand)_command).CanExecute("test string");

            result.Should().BeTrue();
        }

        [TestMethod]
        public void SystemICommand_CanExecute_WithNullParameter_UsesFallback()
        {
            var result = ((System.Windows.Input.ICommand)_command).CanExecute(null);

            result.Should().BeTrue();
        }

        [TestMethod]
        public void SystemICommand_CanExecute_WithEmptyString_UsesFallback()
        {
            var result = ((System.Windows.Input.ICommand)_command).CanExecute("");

            result.Should().BeTrue();
        }

        [TestMethod]
        public void SystemICommand_Execute_WithStringParameter_CreatesDummyContext()
        {
            ((System.Windows.Input.ICommand)_command).Execute("test string");

            _command.WasExecuted.Should().BeTrue();
            _command.LastParameter.Should().Be("test string");
        }

        [TestMethod]
        public void SystemICommand_Execute_WithNullParameter_UsesFallback()
        {
            ((System.Windows.Input.ICommand)_command).Execute(null);

            _command.WasExecuted.Should().BeTrue();
            _testLogger.HasLogEntry(LogLevel.Warning, "Parameter type mismatch").Should().BeFalse();
        }

        [TestMethod]
        public void SystemICommand_Execute_WithEmptyString_UsesFallback()
        {
            ((System.Windows.Input.ICommand)_command).Execute("");

            _command.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void SystemICommand_Execute_WithWhitespaceOnlyString_CreatesContext()
        {
            ((System.Windows.Input.ICommand)_command).Execute("   ");

            _command.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void SystemICommand_Execute_WithInvalidParameterType_LogsWarningAndUsesDefault()
        {
            ((System.Windows.Input.ICommand)_command).Execute(42);

            _command.WasExecuted.Should().BeTrue();
            _testLogger.HasLogEntry(LogLevel.Warning, "Parameter type mismatch").Should().BeTrue();
        }

        #endregion

        #region CommandBase ExecuteAsync Tests

        [TestMethod]
        public async Task ExecuteAsync_WithValidParameter_ExecutesAsynchronously()
        {
            await _command.ExecuteAsync("async test");

            _command.WasExecuted.Should().BeTrue();
            _command.LastParameter.Should().Be("async test");
        }

        [TestMethod]
        public async Task ExecuteAsync_WhenExecuting_IsExecutingIsFalseAfterCompletion()
        {
            _command.ExecutionDelay = TimeSpan.FromMilliseconds(100);
            await _command.ExecuteAsync("test");

            _command.IsExecuting.Should().BeFalse();
            _command.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public async Task ExecuteAsync_DefaultImplementation_RejectsNestedExecutionGuard()
        {
            var action = async () => await ((ICommand)_command).ExecuteAsync();

            await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already executing*");
            _command.WasExecuted.Should().BeFalse();
            _command.IsExecuting.Should().BeFalse();
        }

        [TestMethod]
        public async Task ExecuteAsync_WhenCommandThrows_PropagatesExceptionAndClearsIsExecuting()
        {
            _command.ShouldThrow = true;
            _command.ExceptionToThrow = new InvalidOperationException("Async test exception");

            var action = async () => await _command.ExecuteAsync("test");
            await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("Async test exception");

            _command.IsExecuting.Should().BeFalse();
        }

        [TestMethod]
        public async Task ICommand_ExecuteAsync_WithNullParameter_RejectsNestedExecutionGuard()
        {
            var action = async () => await ((ICommand)_command).ExecuteAsync(null);

            await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already executing*");
            _command.WasExecuted.Should().BeFalse();
        }

        [TestMethod]
        public async Task ICommand_ExecuteAsync_WithValidParameter_RejectsNestedExecutionGuard()
        {
            var action = async () => await ((ICommand)_command).ExecuteAsync("test");

            await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already executing*");
            _command.WasExecuted.Should().BeFalse();
        }

        [TestMethod]
        public async Task ICommand_ExecuteAsync_WithObjectParameter_SetsExceptionHint()
        {
            _command.ShouldThrow = true;
            _command.ExceptionToThrow = new InvalidOperationException("Test exception");

            var action = async () => await ((ICommand)_command).ExecuteAsync("test");
            await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already executing*");

            _command.Hint.Should().Contain("Exception in ExecuteAsync(object?)");
        }

        [TestMethod]
        public async Task ExecuteAsync_Parameterless_SetsExceptionHint()
        {
            _command.ShouldThrow = true;
            _command.ExceptionToThrow = new InvalidOperationException("Test exception");

            var action = async () => await ((ICommand)_command).ExecuteAsync();
            await action.Should().ThrowAsync<InvalidOperationException>();

            _command.Hint.Should().Contain("Exception in ExecuteAsync()");
        }

        [TestMethod]
        public async Task ExecuteAsync_Typed_SetsExceptionHint()
        {
            _command.ShouldThrow = true;
            _command.ExceptionToThrow = new InvalidOperationException("Test exception");

            var action = async () => await _command.ExecuteAsync("test");
            await action.Should().ThrowAsync<InvalidOperationException>();

            _command.Hint.Should().Contain($"Exception in ExecuteAsync({typeof(string).Name})");
        }

        #endregion

        #region CommandBase ExecuteAsync Cancellation Tests

        [TestMethod]
        public async Task ICommand_ExecuteAsync_WithCancellation_SetsCancelledHint()
        {
            var command = new MockCommand("Test", _testLogger);
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await ((ICommand)command).ExecuteAsync("test", cts.Token);

            command.WasExecuted.Should().BeFalse();
            command.Hint.Should().Contain("execution was cancelled");
        }

        [TestMethod]
        public async Task ExecuteAsync_Parameterless_WithCancellation_SetsCancelledHint()
        {
            var command = new MockCommand("Test", _testLogger);
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await command.ExecuteAsync(cts.Token);

            command.WasExecuted.Should().BeFalse();
            command.Hint.Should().Contain("execution was cancelled");
        }

        [TestMethod]
        public async Task ExecuteAsync_Typed_WithCancellation_SetsCancelledHint()
        {
            var command = new MockCommand("Test", _testLogger);
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await command.ExecuteAsync("test", cts.Token);

            command.WasExecuted.Should().BeFalse();
            command.Hint.Should().Contain("execution was cancelled");
        }

        #endregion

        #region CommandBase ExecuteAsync Already Executing Tests

        [TestMethod]
        public async Task ICommandGeneric_ExecuteAsync_WhenAlreadyExecuting_ThrowsInvalidOperationException()
        {
            var slowCommand = new SlowMockCommand(TimeSpan.FromMilliseconds(200), _testLogger);
            ICommand<string?> typedCommand = slowCommand;
            var firstExecution = typedCommand.ExecuteAsync("test1");
            await Task.Delay(50);

            var action = async () => await typedCommand.ExecuteAsync("test2");
            await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already executing*");
            await firstExecution;
        }

        [TestMethod]
        public async Task ExecuteAsync_Parameterless_RejectsNestedExecutionGuard()
        {
            var slowCommand = new SlowMockCommand(TimeSpan.FromMilliseconds(200), _testLogger);

            var action = async () => await slowCommand.ExecuteAsync();
            await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already executing*");
            slowCommand.IsExecuting.Should().BeFalse();
        }

        [TestMethod]
        public async Task ExecuteAsync_Typed_WhenAlreadyExecuting_ThrowsInvalidOperationException()
        {
            var slowCommand = new SlowMockCommand(TimeSpan.FromSeconds(5), _testLogger);
            var firstExecution = slowCommand.ExecuteAsync("test1");
            await Task.Delay(50);

            var action = async () => await slowCommand.ExecuteAsync("test2");
            await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already executing*");
        }

        #endregion

        #region CommandBase PropertyChanged and CanExecuteChanged Tests

        [TestMethod]
        public void PropertyChanged_WhenHintChanges_RaisesEvent()
        {
            var eventRaised = false;
            PropertyChangedEventArgs? eventArgs = null;
            _command.PropertyChanged += (sender, args) => { eventRaised = true; eventArgs = args; };

            _command.Execute("test");

            eventRaised.Should().BeTrue();
            eventArgs?.PropertyName.Should().Be("Hint");
        }

        [TestMethod]
        public void CanExecuteChanged_WhenRaised_NotifiesSubscribers()
        {
            var eventRaised = false;
            _command.CanExecuteChanged += (sender, args) => eventRaised = true;

            _command.GetType()
                .GetMethod("RaiseCanExecuteChanged", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.Invoke(_command, null);

            eventRaised.Should().BeTrue();
        }

        [TestMethod]
        public void IsExecuting_Initially_IsFalse()
        {
            _command.IsExecuting.Should().BeFalse();
        }

        #endregion

        #region CommandBase Disposal Tests

        [TestMethod]
        public void Dispose_WhenExecuting_WaitsForCompletion()
        {
            var slowCommand = new SlowMockCommand(TimeSpan.FromMilliseconds(50), _testLogger);
            var executeTask = Task.Run(() => slowCommand.Execute("test"));
            Task.Delay(10).Wait();

            slowCommand.Dispose();

            executeTask.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue("Command should complete before dispose times out");
            slowCommand.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void Dispose_AfterDisposal_ThrowsObjectDisposedException()
        {
            _command.Dispose();

            var action = () => _command.Execute("test");
            action.Should().Throw<ObjectDisposedException>();
        }

        [TestMethod]
        public void Dispose_ClearsCanExecuteChangedEvent()
        {
            var eventRaised = false;
            _command.CanExecuteChanged += (sender, args) => eventRaised = true;

            _command.Dispose();

            _command.GetType()
                .GetMethod("RaiseCanExecuteChanged", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.Invoke(_command, null);

            eventRaised.Should().BeFalse();
        }

        [TestMethod]
        public void Dispose_ClearsHint()
        {
            _command.Execute("test");
            _command.Dispose();

            _command.Hint.Should().BeNull();
        }

        [TestMethod]
        public void Dispose_WithNonExecutingCommand_CompletesImmediately()
        {
            var command = new MockCommand("Test", _testLogger);
            command.IsExecuting.Should().BeFalse();

            command.Dispose();

            command.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public async Task ExecuteAsync_OverlappingCallIsRejectedWithoutCanExecuteEvaluation()
        {
            var command = new BlockingAsyncCommand(_testLogger, TimeSpan.FromSeconds(5));
            var executeTask = command.ExecuteAsync("first");
            await command.ExecutionStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

            var overlappingCall = async () => await command.ExecuteAsync("reject");

            await overlappingCall.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage($"Command {command.GetType().Name} is already executing.");
            command.CanExecuteCallCount.Should().Be(0);

            command.ReleaseExecution.TrySetResult(true);
            await executeTask;
        }

        [TestMethod]
        public void Dispose_WhileTypedExecuteAsyncRunning_SpinWaitsForCompletion()
        {
            var slowCommand = new SlowMockCommand(TimeSpan.FromMilliseconds(200), _testLogger);
            var executeTask = slowCommand.ExecuteAsync("test");
            Thread.Sleep(50);

            slowCommand.Dispose();

            slowCommand.IsDisposed.Should().BeTrue();
            executeTask.Wait(TimeSpan.FromSeconds(5)).Should().BeTrue();
        }

        [TestMethod]
        public async Task DisposeAsync_WhenNotExecuting_DisposesImmediately()
        {
            var command = new MockCommand("Test", _testLogger);

            await command.DisposeAsync();

            command.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public async Task DisposeAsync_WhenExecuting_WaitsForCompletion()
        {
            var slowCommand = new SlowMockCommand(TimeSpan.FromMilliseconds(200), _testLogger);
            var executeTask = slowCommand.ExecuteAsync("test");
            await Task.Delay(50);

            await slowCommand.DisposeAsync();

            slowCommand.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public async Task DisposeAsync_WhenExecutionExceedsTimeout_DoesNotDisposeActiveCommand()
        {
            var command = new BlockingAsyncCommand(_testLogger, TimeSpan.FromMilliseconds(50));
            var executeTask = command.ExecuteAsync("test");
            await command.ExecutionStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

            var disposeAction = async () => await command.DisposeAsync();

            await disposeAction.Should().ThrowAsync<TimeoutException>();
            command.IsDisposed.Should().BeFalse();
            command.IsExecuting.Should().BeTrue();
            var executeAgain = async () => await command.ExecuteAsync("again");
            await executeAgain.Should().ThrowAsync<ObjectDisposedException>();

            command.ReleaseExecution.TrySetResult(true);
            await executeTask;
            await command.DisposeAsync();

            command.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public async Task DisposeAsync_ConcurrentCallsDisposeResourcesOnce()
        {
            var command = new DisposalCountingCommand(_testLogger);
            var firstDispose = command.DisposeAsync().AsTask();
            await command.ResourceDisposalStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var secondDispose = command.DisposeAsync().AsTask();

            secondDispose.IsCompleted.Should().BeFalse();
            command.ReleaseResourceDisposal.TrySetResult(true);
            await Task.WhenAll(firstDispose, secondDispose);

            command.ResourceDisposalCount.Should().Be(1);
            command.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public async Task Dispose_WhenExecutionExceedsTimeout_DoesNotDisposeActiveCommand()
        {
            var command = new BlockingAsyncCommand(_testLogger, TimeSpan.FromMilliseconds(50));
            var executeTask = command.ExecuteAsync("test");
            await command.ExecutionStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

            var disposeAction = () => command.Dispose();

            disposeAction.Should().Throw<TimeoutException>();
            command.IsDisposed.Should().BeFalse();
            command.IsExecuting.Should().BeTrue();

            command.ReleaseExecution.TrySetResult(true);
            await executeTask;
            command.Dispose();

            command.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public async Task CompositeDisposeAsync_WaitsForChildExecutionBeforeDisposingChild()
        {
            var child = new BlockingAsyncCommand(_testLogger, TimeSpan.FromSeconds(5));
            var composite = new TestCompositeCommand("Composite", [child], true, true, _testLogger);
            var executeTask = composite.ExecuteAsync("test");
            await child.ExecutionStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

            var disposeTask = composite.DisposeAsync().AsTask();
            disposeTask.IsCompleted.Should().BeFalse();

            child.ReleaseExecution.TrySetResult(true);
            await executeTask;
            await disposeTask;

            child.IsDisposed.Should().BeTrue();
            composite.IsDisposed.Should().BeTrue();
        }

        #endregion

        #region CommandBase Interface Coverage Tests

        [TestMethod]
        public void IWithHint_Interface_PropertyAccess_ReturnsHint()
        {
            IWithHint withHintInterface = _command;

            withHintInterface.Hint.Should().Be("Test command");
        }

        [TestMethod]
        public void ICommand_Interface_AllMethods_WorkCorrectly()
        {
            ICommand commandInterface = _command;

            commandInterface.CanExecute().Should().BeTrue();

            commandInterface.Execute();
            _command.WasExecuted.Should().BeTrue();
            _command.Reset();

            var parameterlessAsyncAction = () => commandInterface.ExecuteAsync().GetAwaiter().GetResult();
            parameterlessAsyncAction.Should().Throw<InvalidOperationException>().WithMessage("*already executing*");
            _command.WasExecuted.Should().BeFalse();

            var parameterAsyncAction = () => commandInterface.ExecuteAsync("test").GetAwaiter().GetResult();
            parameterAsyncAction.Should().Throw<InvalidOperationException>().WithMessage("*already executing*");
            _command.WasExecuted.Should().BeFalse();
        }

        [TestMethod]
        public void ICommandGeneric_Interface_AllMethods_WorkCorrectly()
        {
            ICommand<string?> typedInterface = _command;

            typedInterface.CanExecute("test").Should().BeTrue();

            typedInterface.Execute("test");
            _command.WasExecuted.Should().BeTrue();
            _command.LastParameter.Should().Be("test");
            _command.Reset();

            typedInterface.ExecuteAsync("async test").Wait();
            _command.WasExecuted.Should().BeTrue();
            _command.LastParameter.Should().Be("async test");
        }

        [TestMethod]
        public void IDisposableCommand_Interface_DisposesCorrectly()
        {
            IDisposableCommand disposableInterface = _command;

            disposableInterface.Dispose();

            _command.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public void AllProperties_WorkCorrectly()
        {
            var command = new MockCommand("Test hint", _testLogger);

            command.Hint.Should().Be("Test hint");
            command.IsExecuting.Should().BeFalse();
            command.IsDisposed.Should().BeFalse();

            command.Dispose();
            command.IsDisposed.Should().BeTrue();
        }

        #endregion

        #region CompositeCommandBase Constructor Tests

        [TestMethod]
        public void CompositeCommand_Constructor_WithNullDependentCommands_ThrowsArgumentNullException()
        {
            var action = () => new TestCompositeCommand("Test", null!, false, true, _testLogger);
            action.Should().Throw<ArgumentNullException>().WithParameterName("dependentCommands");
        }

        [TestMethod]
        public void CompositeCommand_Constructor_WithEmptyDependentCommands_DoesNotRaiseCollectionChanged()
        {
            var eventRaised = false;
            var composite = new TestCompositeCommand("Test", [], false, true, _testLogger);
            composite.CollectionChanged += (s, e) => eventRaised = true;

            composite.CommandCount.Should().Be(0);
            eventRaised.Should().BeFalse();
        }

        [TestMethod]
        public void CompositeCommand_Constructor_WithNullInDependentCommands_FiltersOutNulls()
        {
            var validCommand = new MockCommand("Valid", _testLogger);
            var composite = new StringParameterCommand("Test", new CommandBase?[] { validCommand, null, null }!, false, true, _testLogger);

            composite.CommandCount.Should().Be(1);
        }

        #endregion

        #region CompositeCommandBase CanCoreExecute Tests

        [TestMethod]
        public void CompositeCommand_CanCoreExecute_WithEmptyCommands_ReturnsFalse()
        {
            var composite = new TestCompositeCommand("Test", [], false, true, _testLogger);

            var result = ((ICommand<string?>)composite).CanExecute("test");

            result.Should().BeFalse();
            composite.Hint.Should().Be("No commands to execute.");
        }

        [TestMethod]
        public void CompositeCommand_CanCoreExecute_WithNonTypedCommand_FallbackToGenericInterface()
        {
            var nonTypedCommand = new NonTypedCommand("NonTyped", _testLogger);
            var composite = new TestCompositeCommand("Composite", [nonTypedCommand], false, true, _testLogger);

            var result = ((ICommand<string?>)composite).CanExecute("test");

            result.Should().BeTrue();
        }

        #endregion

        #region CompositeCommandBase CoreExecute Tests

        [TestMethod]
        public void CompositeCommand_CoreExecute_WithEmptyCommands_ThrowsDebugAssertion()
        {
            var composite = new TestCompositeCommand("Test", [], false, true, _testLogger);

            var action = () => composite.Execute("test");
            action.Should().Throw<Exception>()
                .WithMessage("*CoreExecute should not be called with empty commands*");
        }

        [TestMethod]
        public void CompositeCommand_SequentialExecution_WithErrors_ContinuesWhenStopOnFirstErrorFalse()
        {
            var command1 = new MockCommand("Command1", _testLogger);
            var command2 = new FailingMockCommand("Failing command", _testLogger);
            var command3 = new MockCommand("Command3", _testLogger);
            var composite = new TestCompositeCommand("Test", [command1, command2, command3], false, false, _testLogger);

            composite.Execute("test");

            command1.WasExecuted.Should().BeTrue();
            command2.WasExecuted.Should().BeTrue();
            command3.WasExecuted.Should().BeTrue();
            composite.Hint.Should().Contain("failed");
            _testLogger.HasLogEntry(LogLevel.Warning, "commands failed during execution").Should().BeTrue();
        }

        [TestMethod]
        public void CompositeCommand_SequentialExecution_WithErrors_StopsWhenStopOnFirstErrorTrue()
        {
            var command1 = new MockCommand("Command1", _testLogger);
            var command2 = new FailingMockCommand("Failing command", _testLogger);
            var command3 = new MockCommand("Command3", _testLogger);
            var composite = new TestCompositeCommand("Test", [command1, command2, command3], false, true, _testLogger);

            var action = () => composite.Execute("test");
            action.Should().Throw<AggregateException>();

            command1.WasExecuted.Should().BeTrue();
            command2.WasExecuted.Should().BeTrue();
            command3.WasExecuted.Should().BeFalse();
        }

        [TestMethod]
        public void CompositeCommand_ParallelExecution_WithErrors_ContinuesWhenStopOnFirstErrorFalse()
        {
            var command1 = new MockCommand("Command1", _testLogger);
            var command2 = new FailingMockCommand("Failing command", _testLogger);
            var command3 = new MockCommand("Command3", _testLogger);
            var composite = new TestCompositeCommand("Test", [command1, command2, command3], true, false, _testLogger);

            composite.Execute("test");

            command1.WasExecuted.Should().BeTrue();
            command2.WasExecuted.Should().BeTrue();
            command3.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void CompositeCommand_ParallelExecution_WithStopOnFirstError_ThrowsAggregateException()
        {
            var command1 = new MockCommand("Command1", _testLogger);
            command1.ExecutionDelay = TimeSpan.FromMilliseconds(200);
            var failingCommand = new FailingMockCommand("Failing command", _testLogger);
            var composite = new TestCompositeCommand("Test", [failingCommand, command1], true, true, _testLogger);

            var action = () => composite.Execute("test");
            action.Should().Throw<AggregateException>();
        }

        [TestMethod]
        public void CompositeCommand_ExecuteSingleCommand_WithNonTypedCommand_UsesGenericInterface()
        {
            var nonTypedCommand = new NonTypedCommand("NonTyped", _testLogger);
            var composite = new TestCompositeCommand("Composite", [nonTypedCommand], false, true, _testLogger);

            composite.Execute("test");

            nonTypedCommand.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void CompositeCommand_ExecuteSingleCommand_WithDifferentTypedCommand_UsesSystemInterface()
        {
            var intCommand = new IntParameterCommand("Int command", false, _testLogger);
            var composite = new StringParameterCommand("Test", _testLogger, intCommand);

            composite.Execute("123");

            intCommand.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void CompositeCommand_Execute_WithNonStringParameter_ExecutesViaGenericInterface()
        {
            var command = new MockCommand("Test", _testLogger);
            var composite = new ObjectParameterCompositeCommand("Test", _testLogger, command);

            composite.Execute(42);

            command.WasExecuted.Should().BeTrue();
        }

        #endregion

        #region CompositeCommandBase Event Handling Tests

        [TestMethod]
        public void CompositeCommand_SubscribeToEvents_WithNonCompositeCommand_PropagatesEvents()
        {
            var innerCommand = new MockCommand("Inner", _testLogger);
            var composite = new TestCompositeCommand("Composite", [innerCommand], false, true, _testLogger);

            var propertyChangedRaised = false;
            var canExecuteChangedRaised = false;
            composite.PropertyChanged += (s, e) => propertyChangedRaised = true;
            composite.CanExecuteChanged += (s, e) => canExecuteChangedRaised = true;

            innerCommand.Execute("test");
            innerCommand.GetType()
                .GetMethod("RaiseCanExecuteChanged", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.Invoke(innerCommand, null);

            propertyChangedRaised.Should().BeTrue();
            canExecuteChangedRaised.Should().BeTrue();
        }

        [TestMethod]
        public void CompositeCommand_SubscribeToEvents_WithNestedComposite_PropagatesEvents()
        {
            var innerCommand = new MockCommand("Inner", _testLogger);
            var innerComposite = new StringParameterCommand("InnerComposite", _testLogger, innerCommand);
            var outerComposite = new StringParameterCommand("OuterComposite", _testLogger, innerComposite);

            var eventRaised = false;
            outerComposite.PropertyChanged += (s, e) => eventRaised = true;

            innerCommand.Execute("test");

            eventRaised.Should().BeTrue();
        }

        [TestMethod]
        public void CompositeCommand_SubscribeToEvents_WithDeeplyNestedInnerComposite_SubscribesCollectionChanged()
        {
            var leafCommand = new MockCommand("Leaf", _testLogger);
            var innerInnerComposite = new TestCompositeCommand("InnerInner", [leafCommand], false, true, _testLogger);
            var middleComposite = new TestCompositeCommand("Middle", [innerInnerComposite], false, true, _testLogger);
            var outerComposite = new TestCompositeCommand("Outer", [middleComposite], false, true, _testLogger);

            var propertyChanged = false;
            outerComposite.PropertyChanged += (s, e) => propertyChanged = true;

            leafCommand.Execute("test");

            propertyChanged.Should().BeTrue();
        }

        [TestMethod]
        public void CompositeCommand_DependentCollectionChanged_HandlesOldAndNewItems()
        {
            var command1 = new MockCommand("Command1", _testLogger);
            var innerComposite = new TestCompositeCommand("Inner", [command1], false, true, _testLogger);
            var outerComposite = new TestCompositeCommand("Outer", [innerComposite], false, true, _testLogger);

            var collectionChangedEvents = new List<NotifyCollectionChangedEventArgs>();
            outerComposite.CollectionChanged += (s, e) => collectionChangedEvents.Add(e);

            innerComposite.Dispose();

            collectionChangedEvents.Should().Contain(e => e.Action == NotifyCollectionChangedAction.Reset);
        }

        #endregion

        #region CompositeCommandBase Disposal Tests

        [TestMethod]
        public void CompositeCommand_Dispose_DisposesAllCommands_AndRaisesResetEvent()
        {
            var command1 = new MockCommand("Command1", _testLogger);
            var command2 = new MockCommand("Command2", _testLogger);
            var composite = new TestCompositeCommand("Test", [command1, command2], false, true, _testLogger);

            var resetEventRaised = false;
            composite.CollectionChanged += (s, e) =>
            {
                if (e.Action == NotifyCollectionChangedAction.Reset)
                    resetEventRaised = true;
            };

            composite.Dispose();

            command1.IsDisposed.Should().BeTrue();
            command2.IsDisposed.Should().BeTrue();
            resetEventRaised.Should().BeTrue();
            composite.CommandCount.Should().Be(0);
        }

        [TestMethod]
        public void CompositeCommand_Dispose_WithNestedComposite_DisposesAllLevels()
        {
            var innerCommand = new MockCommand("Inner", _testLogger);
            var middleComposite = new TestCompositeCommand("Middle", [innerCommand], false, true, _testLogger);
            var outerComposite = new TestCompositeCommand("Outer", [middleComposite], false, true, _testLogger);

            outerComposite.Dispose();

            innerCommand.IsDisposed.Should().BeTrue();
            middleComposite.IsDisposed.Should().BeTrue();
            outerComposite.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public void CompositeCommand_Dispose_WithDeeplyNestedInnerComposite_UnsubscribesCollectionChanged()
        {
            var leafCommand = new MockCommand("Leaf", _testLogger);
            var innerInnerComposite = new TestCompositeCommand("InnerInner", [leafCommand], false, true, _testLogger);
            var middleComposite = new TestCompositeCommand("Middle", [innerInnerComposite], false, true, _testLogger);
            var outerComposite = new TestCompositeCommand("Outer", [middleComposite], false, true, _testLogger);

            outerComposite.Dispose();

            outerComposite.IsDisposed.Should().BeTrue();
            outerComposite.CommandCount.Should().Be(0);
        }

        [TestMethod]
        public void CompositeCommand_Dispose_UnsubscribesFromAllEvents()
        {
            var command = new MockCommand("Command", _testLogger);
            var composite = new TestCompositeCommand("Composite", [command], false, true, _testLogger);

            composite.PropertyChanged += (s, e) => { };
            composite.CanExecuteChanged += (s, e) => { };
            composite.CollectionChanged += (s, e) => { };

            composite.Dispose();

            composite.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public void CompositeCommand_Dispose_WithNullDisposableCommands_DoesNotThrow()
        {
            var command = new MockCommand("Test", _testLogger);
            var composite = new StringParameterCommand("Test", _testLogger, command);

            var action = () => composite.Dispose();
            action.Should().NotThrow();
        }

        #endregion

        #region RelatedStringParameterCommand Tests

        [TestMethod]
        public void RelatedStringParameterCommand_InitializeAndGetParameter_WithEmptyParameters_ReturnsNull()
        {
            var context = new CommandStringContext("command");
            var command = new StringParameterCommand("Test", _testLogger);

            var method = typeof(StringParameterCommand)
                .GetMethod("InitializeAndGetParameter", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

            var result = method?.Invoke(command, [context]);

            result.Should().BeNull();
        }

        [TestMethod]
        public void RelatedStringParameterCommand_AllConstructors_WorkCorrectly()
        {
            var command1 = new MockCommand("Test1", _testLogger);
            var command2 = new MockCommand("Test2", _testLogger);

            var related1 = new StringParameterCommand("Hint1", _testLogger, command1, command2);
            related1.CommandCount.Should().Be(2);
            related1.ExecutesInParallel.Should().BeFalse();
            related1.StopsOnFirstError.Should().BeTrue();

            var related2 = new StringParameterCommand("Hint2", [command1, command2], true, false, _testLogger);
            related2.CommandCount.Should().Be(2);
            related2.ExecutesInParallel.Should().BeTrue();
            related2.StopsOnFirstError.Should().BeFalse();
        }

        #endregion

        #region CommandQueueBuilder Tests

        [TestMethod]
        public void CommandQueueBuilder_Constructor_WithNullDefaultHint_ThrowsArgumentNullException()
        {
            var action = () => new CommandQueueBuilder(null!, _testLogger);
            action.Should().Throw<ArgumentNullException>().WithParameterName("defaultHint");
        }

        [TestMethod]
        public void CommandQueueBuilder_Constructor_WithNullLogger_CreatesSuccessfully()
        {
            var builder = new CommandQueueBuilder("Test hint", null);
            using var composite = builder.Build();
            composite.Should().NotBeNull();
        }

        [TestMethod]
        public void CommandQueueBuilder_EnqueueAndDequeue_WorkCorrectly()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            var command = new MockCommand("Cmd", _testLogger);

            builder.EnqueueCommand(command);

            builder.Count.Should().Be(1);
            builder.Contains(command).Should().BeTrue();
            builder.IsEmpty.Should().BeFalse();
        }

        [TestMethod]
        public void CommandQueueBuilder_EnqueueCommands_WithParamsArray_EnqueuesAll()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            builder.EnqueueCommands(new MockCommand("Cmd1", _testLogger), new MockCommand("Cmd2", _testLogger));
            builder.Count.Should().Be(2);
        }

        [TestMethod]
        public void CommandQueueBuilder_EnqueueCommands_WithIEnumerable_EnqueuesAll()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            var cmd1 = new MockCommand("Cmd1", _testLogger);
            var cmd2 = new MockCommand("Cmd2", _testLogger);
            builder.EnqueueCommands(new List<CommandBase> { cmd1, cmd2 });

            builder.Count.Should().Be(2);
            builder.Contains(cmd1).Should().BeTrue();
            builder.Contains(cmd2).Should().BeTrue();
        }

        [TestMethod]
        public void CommandQueueBuilder_EnqueueCommands_WithEmptyInputs_ReturnsBuilder()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            builder.EnqueueCommands().Should().BeSameAs(builder);
            builder.EnqueueCommands(Enumerable.Empty<CommandBase>()).Should().BeSameAs(builder);
            builder.Count.Should().Be(0);
        }

        [TestMethod]
        public void CommandQueueBuilder_DequeueCommand_FromEmptyQueue_ThrowsInvalidOperationException()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            var action = () => builder.DequeueCommand();
            action.Should().Throw<InvalidOperationException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_TryDequeueCommand_FromEmptyAndPopulatedQueue()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            builder.TryDequeueCommand(out var empty).Should().BeFalse();
            empty.Should().BeNull();

            var command = new MockCommand("Test", _testLogger);
            builder.EnqueueCommand(command);
            builder.TryDequeueCommand(out var result).Should().BeTrue();
            result.Should().BeSameAs(command);
        }

        [TestMethod]
        public void CommandQueueBuilder_PeekCommand_WorksCorrectly()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            var cmd1 = new MockCommand("Cmd1", _testLogger);
            builder.EnqueueCommand(cmd1);
            builder.EnqueueCommand(new MockCommand("Cmd2", _testLogger));

            builder.PeekCommand().Should().BeSameAs(cmd1);
            builder.Count.Should().Be(2);
        }

        [TestMethod]
        public void CommandQueueBuilder_PeekCommand_FromEmptyQueue_ThrowsInvalidOperationException()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            var action = () => builder.PeekCommand();
            action.Should().Throw<InvalidOperationException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_TryPeekCommand_FromPopulatedQueue_ReturnsTrue()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            var command = new MockCommand("Test", _testLogger);
            builder.EnqueueCommand(command);

            builder.TryPeekCommand(out var peeked).Should().BeTrue();
            peeked.Should().BeSameAs(command);
            builder.Count.Should().Be(1);
        }

        [TestMethod]
        public void CommandQueueBuilder_Contains_WithNullCommand_ThrowsArgumentNullException()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            var action = () => builder.Contains(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_RemoveCommand_RemovesAllOccurrences()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            var cmd1 = new MockCommand("Cmd1", _testLogger);
            var cmd2 = new MockCommand("Cmd2", _testLogger);
            var cmd3 = new MockCommand("Cmd3", _testLogger);
            builder.EnqueueCommands(cmd1, cmd2, cmd1, cmd3, cmd1);

            builder.RemoveCommand(cmd1);

            builder.Count.Should().Be(2);
            builder.Contains(cmd1).Should().BeFalse();
        }

        [TestMethod]
        public void CommandQueueBuilder_Clear_ReturnsBuilder()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            builder.EnqueueCommand(new MockCommand("Cmd", _testLogger));
            builder.Clear().Should().BeSameAs(builder);
            builder.Count.Should().Be(0);
        }

        [TestMethod]
        public void CommandQueueBuilder_Clone_PreservesCommands()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            builder.EnqueueCommand(new MockCommand("Command", _testLogger));
            using var composite = builder.Clone().Build();
            composite.Should().NotBeNull();
        }

        [TestMethod]
        public void CommandQueueBuilder_BuildWithOptions_Works()
        {
            var builder = new CommandQueueBuilder("Test", _testLogger);
            builder.EnqueueCommand(new MockCommand("Test", _testLogger));
            builder.Build(true, false).Should().NotBeNull();
        }

        #endregion

        #region CommandStackBuilder Tests

        [TestMethod]
        public void CommandStackBuilder_Constructor_WithNullDefaultHint_ThrowsArgumentNullException()
        {
            var action = () => new CommandStackBuilder(null!, _testLogger);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandStackBuilder_Constructor_WithNullLogger_CreatesSuccessfully()
        {
            using var composite = new CommandStackBuilder("Test hint", null).Build();
            composite.Should().NotBeNull();
        }

        [TestMethod]
        public void CommandStackBuilder_PushAndContains_WorkCorrectly()
        {
            var builder = new CommandStackBuilder("Test", _testLogger);
            var cmd1 = new MockCommand("Cmd1", _testLogger);
            var cmd2 = new MockCommand("Cmd2", _testLogger);
            builder.PushCommand(cmd1);

            builder.Contains(cmd1).Should().BeTrue();
            builder.Contains(cmd2).Should().BeFalse();
        }

        [TestMethod]
        public void CommandStackBuilder_PushCommands_WithParamsAndIEnumerable_WorkCorrectly()
        {
            var builder = new CommandStackBuilder("Test", _testLogger);
            var cmd1 = new MockCommand("Cmd1", _testLogger);
            var cmd2 = new MockCommand("Cmd2", _testLogger);
            builder.PushCommands(cmd1, cmd2);
            builder.Count.Should().Be(2);

            var builder2 = new CommandStackBuilder("Test", _testLogger);
            builder2.PushCommands(new List<CommandBase> { cmd1, cmd2 });
            builder2.Count.Should().Be(2);
        }

        [TestMethod]
        public void CommandStackBuilder_PopCommand_FromEmptyStack_ThrowsInvalidOperationException()
        {
            var action = () => new CommandStackBuilder("Test", _testLogger).PopCommand();
            action.Should().Throw<InvalidOperationException>();
        }

        [TestMethod]
        public void CommandStackBuilder_TryPopCommand_FromPopulatedStack_ReturnsTrue()
        {
            var builder = new CommandStackBuilder("Test", _testLogger);
            var command = new MockCommand("Test", _testLogger);
            builder.PushCommand(command);

            builder.TryPopCommand(out var popped).Should().BeTrue();
            popped.Should().BeSameAs(command);
        }

        [TestMethod]
        public void CommandStackBuilder_PeekCommand_WorksCorrectly()
        {
            var builder = new CommandStackBuilder("Test", _testLogger);
            var command = new MockCommand("Cmd", _testLogger);
            builder.PushCommand(command);

            builder.PeekCommand().Should().BeSameAs(command);
            builder.Count.Should().Be(1);
        }

        [TestMethod]
        public void CommandStackBuilder_PeekCommand_FromEmptyStack_ThrowsInvalidOperationException()
        {
            var action = () => new CommandStackBuilder("Test", _testLogger).PeekCommand();
            action.Should().Throw<InvalidOperationException>();
        }

        [TestMethod]
        public void CommandStackBuilder_TryPeekCommand_FromPopulatedStack_ReturnsTrue()
        {
            var builder = new CommandStackBuilder("Test", _testLogger);
            var command = new MockCommand("Test", _testLogger);
            builder.PushCommand(command);

            builder.TryPeekCommand(out var peeked).Should().BeTrue();
            peeked.Should().BeSameAs(command);
            builder.Count.Should().Be(1);
        }

        [TestMethod]
        public void CommandStackBuilder_RemoveCommand_PreservesStackOrder()
        {
            var builder = new CommandStackBuilder("Test", _testLogger);
            var cmd1 = new MockCommand("Cmd1", _testLogger);
            var cmd2 = new MockCommand("Cmd2", _testLogger);
            var cmd3 = new MockCommand("Cmd3", _testLogger);
            builder.PushCommands(cmd1, cmd2, cmd3);

            builder.RemoveCommand(cmd2);

            builder.Count.Should().Be(2);
            builder.Commands.Should().Contain(cmd1);
            builder.Commands.Should().NotContain(cmd2);
        }

        [TestMethod]
        public void CommandStackBuilder_Clear_Works()
        {
            var builder = new CommandStackBuilder("Test", _testLogger);
            builder.PushCommand(new MockCommand("Test", _testLogger));
            builder.Clear().Should().BeSameAs(builder);
            builder.Count.Should().Be(0);
        }

        [TestMethod]
        public void CommandStackBuilder_Clone_MaintainsOriginalOrder()
        {
            var builder = new CommandStackBuilder("Test", _testLogger);
            var cmd1 = new MockCommand("Cmd1", _testLogger);
            var cmd2 = new MockCommand("Cmd2", _testLogger);
            builder.PushCommands(cmd1, cmd2);

            var clone = builder.Clone();

            clone.Count.Should().Be(2);
            builder.Count.Should().Be(2);
            builder.PopCommand().Should().Be(clone.PopCommand());
        }

        [TestMethod]
        public void CommandStackBuilder_BuildInFifoOrder_WorksCorrectly()
        {
            var builder = new CommandStackBuilder("Test", _testLogger);
            builder.PushCommands(new MockCommand("Cmd1", _testLogger), new MockCommand("Cmd2", _testLogger));

            using var composite1 = builder.BuildInFifoOrder();
            composite1.Should().NotBeNull();

            using var composite2 = builder.BuildInFifoOrder(true, false);
            composite2.Should().NotBeNull();
        }

        #endregion

        #region CommandBuilder Tests

        [TestMethod]
        public void CommandBuilder_Constructor_WithNullDefaultHint_ThrowsArgumentNullException()
        {
            var action = () => new CommandBuilder(null!, _testLogger);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_Constructor_WithNullLogger_CreatesSuccessfully()
        {
            using var composite = new CommandBuilder("Test hint", null).Build();
            composite.Should().NotBeNull();
        }

        [TestMethod]
        public void CommandBuilder_AppendAndContains_WorkCorrectly()
        {
            var builder = new CommandBuilder("Test", _testLogger);
            var command = new MockCommand("Cmd", _testLogger);
            builder.AppendCommand(command);

            builder.Count.Should().Be(1);
            builder.Contains(command).Should().BeTrue();
        }

        [TestMethod]
        public void CommandBuilder_CommandsList_ReturnsReadOnlyList()
        {
            var builder = new CommandBuilder("Test", _testLogger);
            var command = new MockCommand("Cmd", _testLogger);
            builder.AppendCommand(command);

            builder.CommandsList.Should().HaveCount(1);
            builder.CommandsList[0].Should().BeSameAs(command);
        }

        [TestMethod]
        public void CommandBuilder_InsertCommand_WithInvalidIndex_ThrowsArgumentOutOfRangeException()
        {
            var builder = new CommandBuilder("Test", _testLogger);
            var command = new MockCommand("Test", _testLogger);

            Action action1 = () => builder.InsertCommand(-1, command);
            action1.Should().Throw<ArgumentOutOfRangeException>();

            Action action2 = () => builder.InsertCommand(1, command);
            action2.Should().Throw<ArgumentOutOfRangeException>();
        }

        [TestMethod]
        public void CommandBuilder_RemoveCommand_WorksCorrectly()
        {
            var builder = new CommandBuilder("Test", _testLogger);
            var cmd1 = new MockCommand("Cmd1", _testLogger);
            var cmd2 = new MockCommand("Cmd2", _testLogger);
            builder.AppendCommands(cmd1, cmd2);

            builder.RemoveCommand(cmd1).Should().BeSameAs(builder);
            builder.Count.Should().Be(1);
            builder.Contains(cmd1).Should().BeFalse();
        }

        [TestMethod]
        public void CommandBuilder_RemoveCommand_WithNull_ThrowsArgumentNullException()
        {
            var action = () => new CommandBuilder("Test", _testLogger).RemoveCommand(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_Contains_WithNull_ThrowsArgumentNullException()
        {
            var action = () => new CommandBuilder("Test", _testLogger).Contains(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_Clear_Works()
        {
            var builder = new CommandBuilder("Test", _testLogger);
            builder.AppendCommand(new MockCommand("Test", _testLogger));
            builder.Clear().Should().BeSameAs(builder);
            builder.Count.Should().Be(0);
        }

        [TestMethod]
        public void CommandBuilder_AppendCommands_WithEmptyInputs_ReturnsBuilder()
        {
            var builder = new CommandBuilder("Test", _testLogger);
            builder.AppendCommands().Should().BeSameAs(builder);
            builder.AppendCommands(Enumerable.Empty<CommandBase>()).Should().BeSameAs(builder);
            builder.Count.Should().Be(0);
        }

        #endregion

        #region ReviewFix Verification Tests

        [TestMethod]
        public void Execute_SetsIsExecutingDuringExecution()
        {
            var command = new MockCommand("Test", _testLogger) { ExecutionDelay = TimeSpan.FromMilliseconds(200) };
            bool? isExecutingDuringExecution = null;

            var executeThread = new Thread(() => command.Execute("test"));
            executeThread.Start();
            Thread.Sleep(50);

            isExecutingDuringExecution = command.IsExecuting;

            executeThread.Join(TimeSpan.FromSeconds(5));

            isExecutingDuringExecution.Should().BeTrue();
            command.IsExecuting.Should().BeFalse();
            command.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public async Task ExecuteAsync_AfterDispose_ThrowsObjectDisposedException()
        {
            var command = new MockCommand("Test", _testLogger);
            command.Dispose();

            var action = async () => await command.ExecuteAsync("test");

            await action.Should().ThrowAsync<ObjectDisposedException>();
        }

        [TestMethod]
        public async Task ExecuteAsync_DoesNotInvokeCanExecute()
        {
            var command = new CanExecuteCountingCommand("Test");

            await command.ExecuteAsync("test");

            command.CanExecuteCallCount.Should().Be(0);
            command.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public async Task DisposeAsync_WhenIdle_DisposesWithoutRedundantWait()
        {
            var command = new MockCommand("Test", _testLogger);

            await command.DisposeAsync();
            command.Dispose(); // Second disposal: Interlocked guard in base class ensures idempotency

            command.IsDisposed.Should().BeTrue();
        }

        #endregion

        #region Test Helper Classes

        private class NullRestrictedCommand : CommandBase<string?>
        {
            public NullRestrictedCommand(string hint, TestLogger logger)
                : base(hint, allowNullParameter: false, logger) { }

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext) =>
                commandContext?.CommandParameters.FirstOrDefault();

            protected override Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        private class PublicHintCommand : CommandBase<string?>
        {
            public PublicHintCommand(string hint, TestLogger logger) : base(hint, logger: logger) { }

            public void SetHint(string? hint) => Hint = hint;

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext) =>
                commandContext?.CommandParameters.FirstOrDefault();

            protected override Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default) => Task.CompletedTask;
        }

        private class CustomCanExecuteHintCommand : CommandBase<string?>
        {
            public bool WasExecuted { get; private set; }

            public CustomCanExecuteHintCommand(string hint, TestLogger logger) : base(hint, logger: logger) { }

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext) =>
                commandContext?.CommandParameters.FirstOrDefault();

            protected override bool CanCoreExecute(string? parameter) { Hint = "Specific can execute error"; return false; }
            protected override Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default)
            {
                WasExecuted = true;
                return Task.CompletedTask;
            }
        }

        private class SpecificExecuteHintCommand : CommandBase<string?>
        {
            public bool WasExecuted { get; private set; }

            public SpecificExecuteHintCommand(string hint, TestLogger logger) : base(hint, logger: logger) { }

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext) =>
                commandContext?.CommandParameters.FirstOrDefault();

            protected override Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default)
            {
                WasExecuted = true;
                Hint = "Specific execute success";
                return Task.CompletedTask;
            }
        }

        private class NoHintSettingCommand : CommandBase<string?>
        {
            public bool WasExecuted { get; private set; }

            public NoHintSettingCommand(string hint, ILogger logger) : base(hint, logger: logger) { }

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext) =>
                commandContext?.CommandParameters.FirstOrDefault();

            protected override Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default)
            {
                WasExecuted = true;
                return Task.CompletedTask;
            }
        }

        private class KeepsDefaultHintCommand : CommandBase<string?>
        {
            public bool WasExecuted { get; private set; }

            public KeepsDefaultHintCommand(string hint, ILogger logger) : base(hint, logger: logger) { }

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext) =>
                commandContext?.CommandParameters.FirstOrDefault();

            protected override Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default)
            {
                WasExecuted = true;
                Hint = DefaultHint;
                return Task.CompletedTask;
            }
        }

        private class IntParameterCommand : CommandBase<int>
        {
            public bool WasExecuted { get; private set; }
            public int LastParameter { get; private set; }

            public IntParameterCommand(string hint, bool allowNullParameter, ILogger logger)
                : base(hint, allowNullParameter, logger) { }

            public override int InitializeAndGetParameter(CommandStringContext? commandContext)
            {
                if (commandContext?.CommandParameters.Any() == true &&
                    int.TryParse(commandContext.CommandParameters.First(), out var result))
                    return result;
                return 0;
            }

            protected override Task CoreExecuteAsync(int parameter, CancellationToken cancellationToken = default)
            {
                WasExecuted = true;
                LastParameter = parameter;
                return Task.CompletedTask;
            }
        }

        private class TestCompositeCommand : CompositeCommandBase<string?>
        {
            public TestCompositeCommand(string hint, CommandBase[] commands, bool executeInParallel, bool stopOnFirstError, ILogger logger)
                : base(hint, commands, executeInParallel, stopOnFirstError, logger) { }

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext) =>
                commandContext?.CommandParameters.FirstOrDefault();
        }

        private class NonTypedCommand : CommandBase
        {
            public bool WasExecuted { get; private set; }

            public NonTypedCommand(string hint, ILogger logger) : base(hint, logger: logger) { }

            public override void Execute() { WasExecuted = true; }
            protected override bool CanExecute(CommandStringContext? context) => true;
            protected override void Execute(CommandStringContext? context) { WasExecuted = true; }
        }

        private class ObjectParameterCompositeCommand : CompositeCommandBase<object>
        {
            public ObjectParameterCompositeCommand(string hint, TestLogger logger, params CommandBase[] commands)
                : base(hint, commands, false, true, logger) { }

            public override object InitializeAndGetParameter(CommandStringContext? commandContext) =>
                commandContext?.CommandParameters.FirstOrDefault() ?? new object();
        }

        private class CanExecuteCountingCommand : CommandBase<string?>
        {
            public int CanExecuteCallCount { get; private set; }
            public bool WasExecuted { get; private set; }

            public CanExecuteCountingCommand(string hint) : base(hint) { }

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext) =>
                commandContext?.CommandParameters.FirstOrDefault();

            protected override bool CanCoreExecute(string? parameter)
            {
                CanExecuteCallCount++;
                return base.CanCoreExecute(parameter);
            }

            protected override Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default)
            {
                WasExecuted = true;
                return Task.CompletedTask;
            }
        }

        private sealed class BlockingAsyncCommand : CommandBase<string?>
        {
            public TaskCompletionSource<bool> ExecutionStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<bool> ReleaseExecution { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public int CanExecuteCallCount { get; private set; }
            public int ParameterInitializationCount { get; private set; }

            public BlockingAsyncCommand(ILogger logger, TimeSpan disposalTimeout) : base("Blocking", logger: logger)
            {
                _disposalTimeout = disposalTimeout;
            }

            private readonly TimeSpan _disposalTimeout;
            protected override TimeSpan DisposalTimeout => _disposalTimeout;

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext)
            {
                ParameterInitializationCount++;
                return commandContext?.CommandParameters.FirstOrDefault();
            }

            protected override bool CanCoreExecute(string? parameter)
            {
                CanExecuteCallCount++;
                return parameter != "reject";
            }

            protected override async Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default)
            {
                ExecutionStarted.TrySetResult(true);
                await ReleaseExecution.Task.WaitAsync(cancellationToken);
            }
        }

        private sealed class DisposalCountingCommand : CommandBase<string?>
        {
            public int ResourceDisposalCount { get; private set; }
            public TaskCompletionSource<bool> ResourceDisposalStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<bool> ReleaseResourceDisposal { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public DisposalCountingCommand(ILogger logger) : base("Disposal counting", logger: logger) { }

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext) => null;
            protected override Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default) => Task.CompletedTask;
            protected override async ValueTask DisposeCommandResourcesAsync()
            {
                ResourceDisposalCount++;
                ResourceDisposalStarted.TrySetResult(true);
                await ReleaseResourceDisposal.Task;
            }
        }

        #endregion
    }

    /// <summary>
    /// Extension methods to support testing of CommandBase internals.
    /// </summary>
    public static class MockCommandExtensions
    {
        public static void SetHintDirectly(this MockCommand command, string? hint)
        {
            var property = typeof(CommandBase).GetProperty("Hint");
            property?.SetValue(command, hint);
        }
    }
}
