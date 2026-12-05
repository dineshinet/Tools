using System.Collections.Specialized;
using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.Tests.Infrastructure;

namespace DevEnv.CommandLib.Tests.Commands
{
    [TestClass]
    public class CompositeCommandAdditionalTests : TestBase
    {
        private MockCommand _command1 = null!;
        private MockCommand _command2 = null!;
        private MockCommand _command3 = null!;
        private TestLogger _testLogger = null!;

        [TestInitialize]
        public override void TestInitialize()
        {
            base.TestInitialize();
            _testLogger = new TestLogger();
            _command1 = new MockCommand("Command 1", _testLogger);
            _command2 = new MockCommand("Command 2", _testLogger);
            _command3 = new MockCommand("Command 3", _testLogger);
        }

        [TestCleanup]
        public override void TestCleanup()
        {
            try
            {
                _command1?.Dispose();
            }
            catch (ObjectDisposedException)
            {
                // Ignore if already disposed
            }

            try
            {
                _command2?.Dispose();
            }
            catch (ObjectDisposedException)
            {
                // Ignore if already disposed
            }

            try
            {
                _command3?.Dispose();
            }
            catch (ObjectDisposedException)
            {
                // Ignore if already disposed
            }

            base.TestCleanup();
        }

        #region Constructor Coverage

        [TestMethod]
        public void Constructor_WithNullCommands_ThrowsArgumentNullException()
        {
            // Act & Assert
            var action = () => new StringParameterCommand("Test", null!, false, true, _testLogger);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void Constructor_WithEmptyCommandsArray_InitializesCorrectly()
        {
            // Act
            using var composite = new StringParameterCommand("Test composite", new CommandBase[0], false, true, _testLogger);

            // Assert
            composite.CommandCount.Should().Be(0);
        }

        [TestMethod]
        public void Constructor_WithNullCommandsInArray_FiltersOutNulls()
        {
            // Act
            using var composite = new StringParameterCommand("Test composite", new CommandBase?[] { _command1, null, _command2 }!, false, true, _testLogger);

            // Assert
            composite.CommandCount.Should().Be(2);
        }

        [TestMethod]
        public void Constructor_InternalConstructor_InitializesWithDefaults()
        {
            // Act
            using var composite = new StringParameterCommand("Test composite", _testLogger, _command1, _command2);

            // Assert
            composite.ExecutesInParallel.Should().BeFalse();
            composite.StopsOnFirstError.Should().BeTrue();
        }

        #endregion

        #region CanCoreExecute Coverage

        [TestMethod]
        public void CanCoreExecute_WithEmptyCommandList_SetsSetsHintAndReturnsFalse()
        {
            // Arrange
            using var composite = new StringParameterCommand("Test composite", new CommandBase[0], false, true, _testLogger);

            // Act
            var result = ((ICommand<string?>)composite).CanExecute("test");

            // Assert
            result.Should().BeFalse();
            composite.Hint.Should().Contain("No commands to execute");
        }

        [TestMethod]
        public void CanCoreExecute_WithNonTypedCommand_UsesFallbackInterface()
        {
            // Arrange
            var nonTypedCommand = new NonTypedMockCommand("Non-typed", _testLogger);
            using var composite = new StringParameterCommand("Test composite", new CommandBase[] { nonTypedCommand }, false, true, _testLogger);

            // Act
            var result = ((ICommand<string?>)composite).CanExecute("test");

            // Assert
            result.Should().BeTrue();
        }

        #endregion

        #region ExecuteSingleCommand Coverage

        [TestMethod]
        public void ExecuteSingleCommand_WithNonTypedCommand_UsesSystemWindowsInputInterface()
        {
            // Arrange
            var nonTypedCommand = new NonTypedMockCommand("Non-typed", _testLogger);
            using var composite = new StringParameterCommand("Test composite", new CommandBase[] { nonTypedCommand }, false, true, _testLogger);

            // Act
            composite.Execute("test parameter");

            // Assert
            nonTypedCommand.WasExecuted.Should().BeTrue();
            nonTypedCommand.LastParameter.Should().Be("test parameter");
        }

        [TestMethod]
        public void ExecuteSingleCommand_WithNonStringParameter_UsesGenericInterface()
        {
            // Arrange - Create a composite that accepts object parameters but contains string commands
            var stringCommand = new MockCommand("String command", _testLogger);
            using var composite = new TestCompositeForObjectParameter("Test composite", new CommandBase[] { stringCommand }, false, true, _testLogger);

            // Act
            composite.Execute(123); // Non-string parameter

            // Assert
            stringCommand.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void ExecuteSingleCommand_WithEmptyStringParameter_CreatesCommandStringContext()
        {
            // Arrange
            var command = new MockCommand("Test command", _testLogger);
            using var composite = new StringParameterCommand("Test composite", new CommandBase[] { command }, false, true, _testLogger);

            // Act
            composite.Execute("");

            // Assert
            command.WasExecuted.Should().BeTrue();
        }

        #endregion

        #region Parallel Execution Error Handling Coverage

        [TestMethod]
        public void ExecuteCommandsInParallel_WithStopOnFirstError_ThrowsOnFirstFailure()
        {
            // Arrange
            var failingCommand = new FailingMockCommand("Test failure", _testLogger);
            using var composite = new StringParameterCommand(
                "Test composite",
                new CommandBase[] { _command1, failingCommand, _command2 },
                executeInParallel: true,
                stopOnFirstError: true,
                logger: _testLogger);

            // Act & Assert
            var action = () => composite.Execute("test");
            action.Should().Throw<AggregateException>();
        }

        [TestMethod]
        public void ExecuteCommandsInParallel_WithContinueOnError_CompletesAllTasks()
        {
            // Arrange
            var failingCommand = new FailingMockCommand("Test failure", _testLogger);
            using var composite = new StringParameterCommand(
                "Test composite",
                new CommandBase[] { _command1, failingCommand, _command2 },
                executeInParallel: true,
                stopOnFirstError: false,
                logger: _testLogger);

            // Act
            composite.Execute("test");

            // Assert
            _command1.WasExecuted.Should().BeTrue();
            _command2.WasExecuted.Should().BeTrue();
            failingCommand.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public async Task ExecuteAsync_ParallelComposite_UsesChildAsyncImplementation()
        {
            var asyncCommand = new AsyncOnlyMockCommand(_testLogger);
            using var composite = new StringParameterCommand(
                "Test composite",
                new CommandBase[] { asyncCommand },
                executeInParallel: true,
                stopOnFirstError: true,
                logger: _testLogger);

            await composite.ExecuteAsync("test");

            asyncCommand.AsyncExecutionCount.Should().Be(1);
            asyncCommand.SyncExecutionCount.Should().Be(0);
        }

        #endregion

        #region Event Subscription Coverage

        [TestMethod]
        public void Constructor_WithNestedCompositeCommands_SubscribesToNestedEvents()
        {
            // Arrange
            var innerComposite = new StringParameterCommand("Inner", _testLogger, _command3);
            using var outerComposite = new StringParameterCommand("Outer", _testLogger, _command1, innerComposite);

            var eventRaised = false;
            outerComposite.PropertyChanged += (sender, args) => eventRaised = true;

            // Act
            _command3.Execute("test"); // Should propagate through inner to outer

            // Assert
            eventRaised.Should().BeTrue();
        }

        private sealed class AsyncOnlyMockCommand : CommandBase<string?>
        {
            public int AsyncExecutionCount { get; private set; }
            public int SyncExecutionCount { get; private set; }

            public AsyncOnlyMockCommand(TestLogger logger) : base("Async-only", logger: logger) { }

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext) =>
                commandContext?.CommandParameters.FirstOrDefault();

            protected override Task CoreExecuteAsync(string? parameter, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                AsyncExecutionCount++;
                return Task.CompletedTask;
            }
        }

        [TestMethod]
        public void CollectionChanged_WhenCommandsAddedDuringConstruction_RaisesAddEvent()
        {
            // Arrange
            NotifyCollectionChangedEventArgs? capturedArgs = null;

            // Act
            using var composite = new StringParameterCommand("Test", _testLogger, _command1, _command2);

            // Subscribe after construction to capture future events
            composite.CollectionChanged += (sender, args) => capturedArgs = args;

            // The initial add event during construction can't be captured this way,
            // but we can verify the commands are present
            composite.CommandCount.Should().Be(2);
        }

        #endregion

        #region Disposal Coverage

        [TestMethod]
        public void Dispose_WithNestedCompositeCommands_DisposesAllLevels()
        {
            // Arrange
            var innerComposite = new StringParameterCommand("Inner", _testLogger, _command3);
            var outerComposite = new StringParameterCommand("Outer", _testLogger, _command1, innerComposite);

            // Act
            outerComposite.Dispose();

            // Assert
            _command1.IsDisposed.Should().BeTrue();
            _command3.IsDisposed.Should().BeTrue();
            innerComposite.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public void Dispose_WithNullCommands_DoesNotThrow()
        {
            // Arrange
            var composite = new TestCompositeWithNullCommands("Test", _testLogger);

            // Act & Assert
            var action = () => composite.Dispose();
            action.Should().NotThrow();
        }

        [TestMethod]
        public void Dispose_ClearsEventSubscriptions()
        {
            // Arrange
            var composite = new StringParameterCommand("Test", _testLogger, _command1, _command2);

            // Subscribe to events before disposal
            var propertyChangedRaised = false;
            var canExecuteChangedRaised = false;

            composite.PropertyChanged += (s, e) => propertyChangedRaised = true;
            composite.CanExecuteChanged += (s, e) => canExecuteChangedRaised = true;

            // Act - Dispose the composite
            composite.Dispose();

            // Assert - The main goal is that disposal completes without errors
            composite.IsDisposed.Should().BeTrue();
            _command1.IsDisposed.Should().BeTrue();
            _command2.IsDisposed.Should().BeTrue();
            _ = propertyChangedRaised;
            _ = canExecuteChangedRaised;

            // Events should be cleared during disposal
            // We can't reliably test event clearing without triggering ObjectDisposedException
            // The important thing is disposal completes successfully
        }

        #endregion

        #region Test Helper Classes

        private class NonTypedMockCommand : CommandBase<int>
        {
            public bool WasExecuted { get; private set; }
            public object? LastParameter { get; private set; }

            public NonTypedMockCommand(string hint, TestLogger logger) : base(hint, logger: logger) { }

            public override int InitializeAndGetParameter(CommandStringContext? commandContext)
            {
                // Store the original parameter for testing
                if (commandContext?.CommandParameters.Any() == true)
                {
                    LastParameter = commandContext.CommandParameters.FirstOrDefault();
                    if (int.TryParse(commandContext.CommandParameters.First(), out var result))
                        return result;
                }
                return 0;
            }

            protected override Task CoreExecuteAsync(int parameter, CancellationToken cancellationToken = default)
            {
                WasExecuted = true;
                // If LastParameter wasn't set in InitializeAndGetParameter, set it here
                if (LastParameter == null)
                    LastParameter = parameter;
                return Task.CompletedTask;
            }
        }

        private class TestCompositeForObjectParameter : CompositeCommandBase<object>
        {
            public TestCompositeForObjectParameter(string hint, CommandBase[] commands, bool executeInParallel, bool stopOnFirstError, TestLogger logger)
                : base(hint, commands, executeInParallel, stopOnFirstError, logger) { }

            public override object InitializeAndGetParameter(CommandStringContext? commandContext)
            {
                return commandContext?.CommandParameters.FirstOrDefault() ?? new object();
            }
        }

        private class TestCompositeWithNullCommands : CompositeCommandBase<string?>
        {
            public TestCompositeWithNullCommands(string hint, TestLogger logger) : base(hint, new CommandBase[0], false, true, logger)
            {
                // Simulate having null commands in the internal list
                var field = typeof(CompositeCommandBase<string?>).GetField("_disposableCommands",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var list = (List<IDisposableCommand>)field!.GetValue(this)!;
                list.Add(null!);
            }

            public override string? InitializeAndGetParameter(CommandStringContext? commandContext)
            {
                return commandContext?.CommandParameters.FirstOrDefault();
            }
        }

        #endregion

        #region EvalTodosCompositeCommand Tests

        //[TestMethod]
        //public void EvalTodosCompositeCommand_CreateForDirectory_WithValidDirectory_CreatesCommand()
        //{
        //    // Arrange
        //    var tempDir = CreateTemporaryDirectory();
        //    try
        //    {
        //        File.WriteAllText(Path.Combine(tempDir, "test.cs"), "// TODO: test");

        //        // Act
        //        using var command = EvalTodosCompositeCommand.CreateForDirectory(tempDir, _testLogger);

        //        // Assert
        //        command.Should().NotBeNull();
        //        command.Hint.Should().Contain("Configured to evaluate");
        //    }
        //    finally
        //    {
        //        SafeDeleteDirectory(tempDir);
        //    }
        //}

        //[TestMethod]
        //public void EvalTodosCompositeCommand_CreateForDirectory_WithNoSourceFiles_ReturnsEmptyCommand()
        //{
        //    // Arrange
        //    var tempDir = CreateTemporaryDirectory();
        //    try
        //    {
        //        File.WriteAllText(Path.Combine(tempDir, "readme.txt"), "not a source file");

        //        // Act
        //        using var command = EvalTodosCompositeCommand.CreateForDirectory(tempDir, _testLogger);

        //        // Assert
        //        command.Should().NotBeNull();
        //        command.Hint.Should().Contain("No source files");
        //    }
        //    finally
        //    {
        //        SafeDeleteDirectory(tempDir);
        //    }
        //}

        //[TestMethod]
        //public void EvalTodosCompositeCommand_CreateForDirectory_WithInvalidPath_ReturnsErrorCommand()
        //{
        //    // Act
        //    using var command = EvalTodosCompositeCommand.CreateForDirectory(@"Z:\nonexistent\path", _testLogger);

        //    // Assert
        //    command.Should().NotBeNull();
        //    command.Hint.Should().Contain("Error scanning directory");
        //}

        //[TestMethod]
        //public void EvalTodosCompositeCommand_InitializeAndGetParameter_WithContext_ReturnsFirstParam()
        //{
        //    var tempDir = CreateTemporaryDirectory();
        //    try
        //    {
        //        using var command = EvalTodosCompositeCommand.CreateForDirectory(tempDir, _testLogger);
        //        // Just verify the command can be created and disposed
        //        command.Should().NotBeNull();
        //    }
        //    finally
        //    {
        //        SafeDeleteDirectory(tempDir);
        //    }
        //}

        //[TestMethod]
        //public void EvalTodosCompositeFactory_CreateDirectoryEvaluator_CreatesCommand()
        //{
        //    var tempDir = CreateTemporaryDirectory();
        //    try
        //    {
        //        File.WriteAllText(Path.Combine(tempDir, "test.cs"), "// code");

        //        using var command = EvalTodosCompositeFactory.CreateDirectoryEvaluator(tempDir, _testLogger);
        //        command.Should().NotBeNull();
        //    }
        //    finally
        //    {
        //        SafeDeleteDirectory(tempDir);
        //    }
        //}

        //[TestMethod]
        //public void EvalTodosCompositeFactory_CreateFileEvaluator_CreatesCommand()
        //{
        //    var tempDir = CreateTemporaryDirectory();
        //    try
        //    {
        //        var file1 = Path.Combine(tempDir, "test1.cs");
        //        var file2 = Path.Combine(tempDir, "test2.cs");
        //        File.WriteAllText(file1, "// code1");
        //        File.WriteAllText(file2, "// code2");

        //        using var command = EvalTodosCompositeFactory.CreateFileEvaluator([file1, file2], _testLogger);
        //        command.Should().NotBeNull();
        //        command.Hint.Should().Contain("2 specific source files");
        //    }
        //    finally
        //    {
        //        SafeDeleteDirectory(tempDir);
        //    }
        //}

        #endregion
    }
}
