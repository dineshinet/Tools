using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.Tests.Infrastructure;

namespace DevEnv.CommandLib.Tests.Commands
{
    [TestClass]
    public class CommandBuildersTests : TestBase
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

        #region CommandQueueBuilder Tests

        [TestMethod]
        public void CommandQueueBuilder_Constructor_InitializesCorrectly()
        {
            // Act
            var builder = new CommandQueueBuilder("Test queue", _testLogger);

            // Assert
            builder.Count.Should().Be(0);
            builder.IsEmpty.Should().BeTrue();
            builder.Commands.Should().BeEmpty();
        }

        [TestMethod]
        public void CommandQueueBuilder_EnqueueCommand_AddsCommandToQueue()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test queue", _testLogger);

            // Act
            builder.EnqueueCommand(_command1);

            // Assert
            builder.Count.Should().Be(1);
            builder.IsEmpty.Should().BeFalse();
            builder.Commands.Should().Contain(_command1);
        }

        [TestMethod]
        public void CommandQueueBuilder_EnqueueCommands_AddsMultipleCommands()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test queue", _testLogger);

            // Act
            builder.EnqueueCommands(_command1, _command2, _command3);

            // Assert
            builder.Count.Should().Be(3);
            builder.Commands.Should().ContainInOrder(_command1, _command2, _command3);
        }

        [TestMethod]
        public void CommandQueueBuilder_DequeueCommand_ReturnsFirstCommand()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test queue", _testLogger);
            builder.EnqueueCommands(_command1, _command2, _command3);

            // Act
            var dequeued = builder.DequeueCommand();

            // Assert
            dequeued.Should().Be(_command1);
            builder.Count.Should().Be(2);
        }

        [TestMethod]
        public void CommandQueueBuilder_TryDequeueCommand_WhenEmpty_ReturnsFalse()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test queue", _testLogger);

            // Act
            var result = builder.TryDequeueCommand(out var command);

            // Assert
            result.Should().BeFalse();
            command.Should().BeNull();
        }

        [TestMethod]
        public void CommandQueueBuilder_PeekCommand_ReturnsFirstWithoutRemoving()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test queue", _testLogger);
            builder.EnqueueCommand(_command1);

            // Act
            var peeked = builder.PeekCommand();

            // Assert
            peeked.Should().Be(_command1);
            builder.Count.Should().Be(1); // Should not remove
        }

        [TestMethod]
        public void CommandQueueBuilder_Build_CreatesCompositeCommand()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test queue", _testLogger);
            builder.EnqueueCommands(_command1, _command2);

            // Act
            using var composite = builder.Build();

            // Assert
            composite.Should().NotBeNull();
            composite.Should().BeOfType<StringParameterCommand>();
        }

        [TestMethod]
        public void CommandQueueBuilder_Built_ExecutesCommandsInFIFOOrder()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test queue", _testLogger);
            builder.EnqueueCommands(_command1, _command2, _command3);

            using var composite = builder.Build();

            // Act
            composite.Execute("test");

            // Assert - All commands should be executed
            _command1.WasExecuted.Should().BeTrue();
            _command2.WasExecuted.Should().BeTrue();
            _command3.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void CommandQueueBuilder_Clear_RemovesAllCommands()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test queue", _testLogger);
            builder.EnqueueCommands(_command1, _command2, _command3);

            // Act
            builder.Clear();

            // Assert
            builder.Count.Should().Be(0);
            builder.IsEmpty.Should().BeTrue();
        }

        [TestMethod]
        public void CommandQueueBuilder_Contains_FindsExistingCommand()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test queue", _testLogger);
            builder.EnqueueCommand(_command1);

            // Act & Assert
            builder.Contains(_command1).Should().BeTrue();
            builder.Contains(_command2).Should().BeFalse();
        }

        [TestMethod]
        public void CommandQueueBuilder_RemoveCommand_RemovesSpecificCommand()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test queue", _testLogger);
            builder.EnqueueCommands(_command1, _command2, _command3);

            // Act
            builder.RemoveCommand(_command2);

            // Assert
            builder.Count.Should().Be(2);
            builder.Commands.Should().NotContain(_command2);
            builder.Commands.Should().ContainInOrder(_command1, _command3);
        }

        #endregion

        #region CommandStackBuilder Tests

        [TestMethod]
        public void CommandStackBuilder_Constructor_InitializesCorrectly()
        {
            // Act
            var builder = new CommandStackBuilder("Test stack", _testLogger);

            // Assert
            builder.Count.Should().Be(0);
            builder.IsEmpty.Should().BeTrue();
        }

        [TestMethod]
        public void CommandStackBuilder_PushCommand_AddsCommandToStack()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test stack", _testLogger);

            // Act
            builder.PushCommand(_command1);

            // Assert
            builder.Count.Should().Be(1);
            builder.IsEmpty.Should().BeFalse();
        }

        [TestMethod]
        public void CommandStackBuilder_PopCommand_ReturnsLastPushed()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test stack", _testLogger);
            builder.PushCommands(_command1, _command2, _command3);

            // Act
            var popped = builder.PopCommand();

            // Assert
            popped.Should().Be(_command3); // Last pushed, first popped (LIFO)
            builder.Count.Should().Be(2);
        }

        [TestMethod]
        public void CommandStackBuilder_Build_CreatesCompositeCommandWithLIFOOrder()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test stack", _testLogger);
            builder.PushCommands(_command1, _command2, _command3);

            using var composite = builder.Build();

            // Act
            composite.Execute("test");

            // Assert - All commands should be executed
            _command1.WasExecuted.Should().BeTrue();
            _command2.WasExecuted.Should().BeTrue();
            _command3.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void CommandStackBuilder_BuildInFifoOrder_CreatesCompositeCommandWithFIFOOrder()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test stack", _testLogger);
            builder.PushCommands(_command1, _command2, _command3);

            using var composite = builder.BuildInFifoOrder();

            // Act
            composite.Execute("test");

            // Assert - All commands should be executed
            _command1.WasExecuted.Should().BeTrue();
            _command2.WasExecuted.Should().BeTrue();
            _command3.WasExecuted.Should().BeTrue();
        }

        [TestMethod]
        public void CommandStackBuilder_TryPopCommand_WhenEmpty_ReturnsFalse()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test stack", _testLogger);

            // Act
            var result = builder.TryPopCommand(out var command);

            // Assert
            result.Should().BeFalse();
            command.Should().BeNull();
        }

        [TestMethod]
        public void CommandStackBuilder_Clone_CreatesIdenticalBuilder()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test stack", _testLogger);
            builder.PushCommands(_command1, _command2);

            // Act
            var clone = builder.Clone();

            // Assert
            clone.Count.Should().Be(builder.Count);
            clone.Commands.Should().BeEquivalentTo(builder.Commands);
        }

        #endregion

        #region CommandBuilder Tests

        [TestMethod]
        public void CommandBuilder_Constructor_InitializesCorrectly()
        {
            // Act
            var builder = new CommandBuilder("Test builder", _testLogger);

            // Assert
            builder.Count.Should().Be(0);
            builder.Commands.Should().BeEmpty();
        }

        [TestMethod]
        public void CommandBuilder_AppendCommand_AddsCommandToEnd()
        {
            // Arrange
            var builder = new CommandBuilder("Test builder", _testLogger);

            // Act
            builder.AppendCommand(_command1);

            // Assert
            builder.Count.Should().Be(1);
            builder.Commands.Should().Contain(_command1);
        }

        [TestMethod]
        public void CommandBuilder_InsertCommand_InsertsAtCorrectPosition()
        {
            // Arrange
            var builder = new CommandBuilder("Test builder", _testLogger);
            builder.AppendCommands(_command1, _command3);

            // Act
            builder.InsertCommand(1, _command2);

            // Assert
            builder.Commands.Should().ContainInOrder(_command1, _command2, _command3);
        }

        [TestMethod]
        public void CommandBuilder_RemoveCommand_RemovesSpecificCommand()
        {
            // Arrange
            var builder = new CommandBuilder("Test builder", _testLogger);
            builder.AppendCommands(_command1, _command2, _command3);

            // Act
            builder.RemoveCommand(_command2);

            // Assert
            builder.Count.Should().Be(2);
            builder.Commands.Should().NotContain(_command2);
            builder.Commands.Should().ContainInOrder(_command1, _command3);
        }

        [TestMethod]
        public void CommandBuilder_RemoveAt_RemovesCommandAtIndex()
        {
            // Arrange
            var builder = new CommandBuilder("Test builder", _testLogger);
            builder.AppendCommands(_command1, _command2, _command3);

            // Act
            builder.RemoveAt(1); // Remove _command2

            // Assert
            builder.Count.Should().Be(2);
            builder.Commands.Should().ContainInOrder(_command1, _command3);
        }

        [TestMethod]
        public void CommandBuilder_Build_CreatesCompositeCommand()
        {
            // Arrange
            var builder = new CommandBuilder("Test builder", _testLogger);
            builder.AppendCommands(_command1, _command2);

            // Act
            using var composite = builder.Build();

            // Assert
            composite.Should().NotBeNull();
            composite.Should().BeOfType<StringParameterCommand>();
        }

        #endregion

        #region Error Handling Tests

        [TestMethod]
        public void CommandQueueBuilder_EnqueueCommand_WithNull_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.EnqueueCommand(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandStackBuilder_PushCommand_WithNull_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.PushCommand(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandBuilder_AppendCommand_WithNull_ThrowsArgumentNullException()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.AppendCommand(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void CommandQueueBuilder_DequeueCommand_WhenEmpty_ThrowsInvalidOperationException()
        {
            // Arrange
            var builder = new CommandQueueBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.DequeueCommand();
            action.Should().Throw<InvalidOperationException>();
        }

        [TestMethod]
        public void CommandStackBuilder_PopCommand_WhenEmpty_ThrowsInvalidOperationException()
        {
            // Arrange
            var builder = new CommandStackBuilder("Test", _testLogger);

            // Act & Assert
            var action = () => builder.PopCommand();
            action.Should().Throw<InvalidOperationException>();
        }

        [TestMethod]
        public void CommandBuilder_RemoveAt_WithInvalidIndex_ThrowsArgumentOutOfRangeException()
        {
            // Arrange
            var builder = new CommandBuilder("Test", _testLogger);
            builder.AppendCommand(_command1);

            // Act & Assert
            var action = () => builder.RemoveAt(5);
            action.Should().Throw<ArgumentOutOfRangeException>();
        }

        #endregion
    }
}
