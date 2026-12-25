using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.Tests.Infrastructure;

namespace DevEnv.CommandLib.Tests.Commands
{
    [TestClass]
    public class RelatedStringParameterCommandTests : TestBase
    {
        private MockCommand _command1 = null!;
        private MockCommand _command2 = null!;
        private TestLogger _testLogger = null!;

        [TestInitialize]
        public override void TestInitialize()
        {
            base.TestInitialize();
            _testLogger = new TestLogger();
            _command1 = new MockCommand("Command 1", _testLogger);
            _command2 = new MockCommand("Command 2", _testLogger);
        }

        [TestCleanup]
        public override void TestCleanup()
        {
            _command1?.Dispose();
            _command2?.Dispose();
            base.TestCleanup();
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithNullContext_ReturnsNull()
        {
            // Arrange
            using var command = new StringParameterCommand("Test", _testLogger, _command1);

            // Act
            ((System.Windows.Input.ICommand)command).Execute(null);

            // Assert
            _command1.WasExecuted.Should().BeTrue();
            _command1.LastParameter.Should().BeNull();
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithEmptyParameters_ReturnsNull()
        {
            // Arrange
            using var command = new StringParameterCommand("Test", _testLogger, _command1);
            var context = CreateCommandContext("command");

            // Act
            ((System.Windows.Input.ICommand)command).Execute(context);

            // Assert
            _command1.WasExecuted.Should().BeTrue();
            _command1.LastParameter.Should().BeNull();
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithSingleParameter_ReturnsParameter()
        {
            // Arrange
            using var command = new StringParameterCommand("Test", _testLogger, _command1);
            var context = CreateCommandContext("command | param1");

            // Act
            ((System.Windows.Input.ICommand)command).Execute(context);

            // Assert
            _command1.WasExecuted.Should().BeTrue();
            _command1.LastParameter.Should().Be("param1");
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithMultipleParameters_JoinsWithSpaces()
        {
            // Arrange
            using var command = new StringParameterCommand("Test", _testLogger, _command1);
            var context = CreateCommandContext("command | param1 | param2 | param3");

            // Act
            ((System.Windows.Input.ICommand)command).Execute(context);

            // Assert
            _command1.WasExecuted.Should().BeTrue();
            _command1.LastParameter.Should().Be("param1 param2 param3");
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithParametersContainingSpaces_PreservesSpaces()
        {
            // Arrange
            using var command = new StringParameterCommand("Test", _testLogger, _command1);
            var context = CreateCommandContext("command | param with spaces | another param");

            // Act
            ((System.Windows.Input.ICommand)command).Execute(context);

            // Assert
            _command1.WasExecuted.Should().BeTrue();
            _command1.LastParameter.Should().Be("param with spaces another param");
        }

        [TestMethod]
        public void Constructor_AllOverloads_WorkCorrectly()
        {
            // Test internal constructor
            using var command1 = new StringParameterCommand("Test 1", _testLogger, _command1);
            command1.ExecutesInParallel.Should().BeFalse();
            command1.StopsOnFirstError.Should().BeTrue();

            // Test full constructor
            using var command2 = new StringParameterCommand(
                "Test 2",
                new[] { _command1, _command2 },
                executeInParallel: true,
                stopOnFirstError: false,
                logger: _testLogger);
            command2.ExecutesInParallel.Should().BeTrue();
            command2.StopsOnFirstError.Should().BeFalse();
        }
    }
}
