using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.Tests.Infrastructure;

namespace DevEnv.CommandLib.Tests.Commands
{
    [TestClass]
    public class CommandBuildersAdditionalTests : TestBase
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
            _command1?.Dispose();
            _command2?.Dispose();
            _command3?.Dispose();
            base.TestCleanup();
        }

        #region CommandQueueBuilder Additional Coverage

        [TestMethod]
        public void CommandQueueBuilder_Constructor_WithNullHint_ThrowsArgumentNullException()
        {
            // Act & Assert
            var action = () => new CommandQueueBuilder(null!, _testLogger);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_EnqueueCommands_WithNullArray_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.EnqueueCommands(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_EnqueueCommands_WithNullEnumerable_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.EnqueueCommands((IEnumerable<CommandBase>)null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_EnqueueCommands_WithNullElementInArray_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.EnqueueCommands(_command1, null!, _command2);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_EnqueueCommands_WithNullElementInEnumerable_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);
            var commands = new CommandBase?[] { _command1, null, _command2 };

            // Act & Assert
            var action = () => builder.EnqueueCommands(commands!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_TryDequeueCommand_WhenNotEmpty_ReturnsTrue()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);
            builder.EnqueueCommand(_command1);

            // Act
            var result = builder.TryDequeueCommand(out var command);

            // Assert
            result.Should().BeTrue();
            command.Should().Be(_command1);
            builder.Count.Should().Be(0);
        }

        [TestMethod]
        public void CommandQueueBuilder_PeekCommand_WhenEmpty_ThrowsInvalidOperationException()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.PeekCommand();
            action.Should().Throw<InvalidOperationException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_TryPeekCommand_WhenNotEmpty_ReturnsTrue()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);
            builder.EnqueueCommand(_command1);

            // Act
            var result = builder.TryPeekCommand(out var command);

            // Assert
            result.Should().BeTrue();
            command.Should().Be(_command1);
            builder.Count.Should().Be(1); // Should not remove
        }

        [TestMethod]
        public void CommandQueueBuilder_TryPeekCommand_WhenEmpty_ReturnsFalse()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);

            // Act
            var result = builder.TryPeekCommand(out var command);

            // Assert
            result.Should().BeFalse();
            command.Should().BeNull();
        }

        [TestMethod]
        public void CommandQueueBuilder_Contains_WithNullCommand_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.Contains(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_RemoveCommand_WithNullCommand_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.RemoveCommand(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_RemoveCommand_WithNonExistentCommand_DoesNotThrow()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);
            builder.EnqueueCommand(_command1);
            var nonExistentCommand = new MockCommand("Non-existent", _testLogger);

            // Act & Assert
            var action = () => builder.RemoveCommand(nonExistentCommand);
            action.Should().NotThrow();
            builder.Count.Should().Be(1);
        }

        [TestMethod]
        public void CommandQueueBuilder_Clone_CreatesIndependentCopy()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);
            builder.EnqueueCommands(_command1, _command2);

            // Act
            var clone = builder.Clone();
            clone.EnqueueCommand(_command3);

            // Assert
            builder.Count.Should().Be(2);
            clone.Count.Should().Be(3);
        }

        #endregion

        #region CommandStackBuilder Additional Coverage

        [TestMethod]
        public void CommandStackBuilder_Constructor_WithNullHint_ThrowsArgumentNullException()
        {
            // Act & Assert
            var action = () => new CommandStackBuilder(null!, _testLogger);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandStackBuilder_PushCommands_WithNullArray_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.PushCommands(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandStackBuilder_PushCommands_WithNullEnumerable_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.PushCommands((IEnumerable<CommandBase>)null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandStackBuilder_PushCommands_WithNullElementInArray_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.PushCommands(_command1, null!, _command2);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandStackBuilder_TryPopCommand_WhenNotEmpty_ReturnsTrue()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);
            builder.PushCommand(_command1);

            // Act
            var result = builder.TryPopCommand(out var command);

            // Assert
            result.Should().BeTrue();
            command.Should().Be(_command1);
            builder.Count.Should().Be(0);
        }

        [TestMethod]
        public void CommandStackBuilder_PeekCommand_WhenEmpty_ThrowsInvalidOperationException()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.PeekCommand();
            action.Should().Throw<InvalidOperationException>();
        }

        [TestMethod]
        public void CommandStackBuilder_TryPeekCommand_WhenNotEmpty_ReturnsTrue()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);
            builder.PushCommand(_command1);

            // Act
            var result = builder.TryPeekCommand(out var command);

            // Assert
            result.Should().BeTrue();
            command.Should().Be(_command1);
            builder.Count.Should().Be(1); // Should not remove
        }

        [TestMethod]
        public void CommandStackBuilder_TryPeekCommand_WhenEmpty_ReturnsFalse()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);

            // Act
            var result = builder.TryPeekCommand(out var command);

            // Assert
            result.Should().BeFalse();
            command.Should().BeNull();
        }

        [TestMethod]
        public void CommandStackBuilder_Contains_WithNullCommand_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.Contains(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandStackBuilder_RemoveCommand_WithNullCommand_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.RemoveCommand(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandStackBuilder_RemoveCommand_WithNonExistentCommand_DoesNotThrow()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);
            builder.PushCommand(_command1);
            var nonExistentCommand = new MockCommand("Non-existent", _testLogger);

            // Act & Assert
            var action = () => builder.RemoveCommand(nonExistentCommand);
            action.Should().NotThrow();
            builder.Count.Should().Be(1);
        }

        [TestMethod]
        public void CommandStackBuilder_BuildInFifoOrder_WithExecutionOptions_CreatesCompositeWithOptions()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);
            builder.PushCommands(_command1, _command2);

            // Act
            using var composite = builder.BuildInFifoOrder(executeInParallel: true, stopOnFirstError: false);

            // Assert
            composite.Should().NotBeNull();
            composite.Should().BeOfType<StringParameterCommand>();
        }

        [TestMethod]
        public void CommandStackBuilder_Build_WithExecutionOptions_CreatesCompositeWithOptions()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);
            builder.PushCommands(_command1, _command2);

            // Act
            using var composite = builder.Build(executeInParallel: true, stopOnFirstError: false);

            // Assert
            composite.Should().NotBeNull();
            composite.Should().BeOfType<StringParameterCommand>();
        }

        #endregion

        #region CommandBuilder Additional Coverage

        [TestMethod]
        public void CommandBuilder_Constructor_WithNullHint_ThrowsArgumentNullException()
        {
            // Act & Assert
            var action = () => new CommandBuilder(null!, _testLogger);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_InsertCommand_WithNullCommand_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.InsertCommand(0, null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_InsertCommand_WithInvalidIndex_ThrowsArgumentOutOfRangeException()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.InsertCommand(-1, _command1);
            action.Should().Throw<ArgumentOutOfRangeException>();
        }

        [TestMethod]
        public void CommandBuilder_InsertCommand_WithIndexEqualToCount_InsertsAtEnd()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);
            builder.AppendCommand(_command1);

            // Act
            builder.InsertCommand(1, _command2); // Index equal to count

            // Assert
            builder.Count.Should().Be(2);
            builder.Commands.Should().ContainInOrder(_command1, _command2);
        }

        [TestMethod]
        public void CommandBuilder_RemoveAt_WithInvalidIndex_ThrowsArgumentOutOfRangeException()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.RemoveAt(0);
            action.Should().Throw<ArgumentOutOfRangeException>();
        }

        [TestMethod]
        public void CommandBuilder_RemoveCommand_WithNullCommand_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.RemoveCommand(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_Contains_WithNullCommand_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.Contains(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_AppendCommands_WithNullArray_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.AppendCommands(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_AppendCommands_WithNullEnumerable_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.AppendCommands((IEnumerable<CommandBase>)null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_AppendCommands_WithNullElementInArray_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.AppendCommands(_command1, null!, _command2);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_AppendCommands_WithNullElementInEnumerable_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);
            var commands = new CommandBase?[] { _command1, null, _command2 };

            // Act & Assert
            var action = () => builder.AppendCommands(commands!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_RemoveCommand_WithNonExistentCommand_DoesNotThrow()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);
            builder.AppendCommand(_command1);
            var nonExistentCommand = new MockCommand("Non-existent", _testLogger);

            // Act & Assert
            var action = () => builder.RemoveCommand(nonExistentCommand);
            action.Should().NotThrow();
            builder.Count.Should().Be(1);
        }

        #endregion
    }
}
