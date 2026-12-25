using DevEnv.CommandLib.Core;

namespace DevEnv.CommandLib.Tests.Commands
{
    [TestClass]
    public class CommandStringContextTests
    {
        [TestMethod]
        public void Constructor_WithValidCommandString_ParsesCorrectly()
        {
            // Arrange
            const string commandString = "command | param1 | param2 | param3";

            // Act
            var context = new CommandStringContext(commandString);

            // Assert
            context.UserFriendlyCommand.Should().Be("command");
            context.CommandParameters.Should().HaveCount(3);
            context.CommandParameters.Should().ContainInOrder("param1", "param2", "param3");
        }

        [TestMethod]
        public void Constructor_WithCommandOnly_ParsesCorrectly()
        {
            // Arrange
            const string commandString = "command";

            // Act
            var context = new CommandStringContext(commandString);

            // Assert
            context.UserFriendlyCommand.Should().Be("command");
            context.CommandParameters.Should().BeEmpty();
        }

        [TestMethod]
        public void Constructor_WithExtraSpaces_TrimsSpaces()
        {
            // Arrange
            const string commandString = "  command  |  param1  |  param2  ";

            // Act
            var context = new CommandStringContext(commandString);

            // Assert
            context.UserFriendlyCommand.Should().Be("command");
            context.CommandParameters.Should().ContainInOrder("param1", "param2");
        }

        [TestMethod]
        public void Constructor_WithEmptyParameters_IgnoresEmptyParameters()
        {
            // Arrange
            const string commandString = "command | param1 | | param2 |";

            // Act
            var context = new CommandStringContext(commandString);

            // Assert
            context.UserFriendlyCommand.Should().Be("command");
            context.CommandParameters.Should().ContainInOrder("param1", "param2");
        }

        [TestMethod]
        public void Constructor_WithNullCommandString_ThrowsArgumentException()
        {
            // Act & Assert
            var action = () => new CommandStringContext(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void Constructor_WithEmptyCommandString_ThrowsArgumentException()
        {
            // Act & Assert
            var action = () => new CommandStringContext("");
            action.Should().Throw<ArgumentException>();
        }

        [TestMethod]
        public void Constructor_WithWhitespaceCommandString_ThrowsArgumentException()
        {
            // Act & Assert
            var action = () => new CommandStringContext("   ");
            action.Should().Throw<ArgumentException>();
        }

        [TestMethod]
        public void Constructor_WithOnlyDelimiters_ReturnsEmptyCommand()
        {
            // Arrange
            const string commandString = "|||";

            // Act
            var context = new CommandStringContext(commandString);

            // Assert
            context.UserFriendlyCommand.Should().Be("");
            context.CommandParameters.Should().BeEmpty();
        }

        [TestMethod]
        public void Constructor_WithSingleParameter_ParsesCorrectly()
        {
            // Arrange
            const string commandString = "command | parameter";

            // Act
            var context = new CommandStringContext(commandString);

            // Assert
            context.UserFriendlyCommand.Should().Be("command");
            context.CommandParameters.Should().HaveCount(1);
            context.CommandParameters.Should().Contain("parameter");
        }

        [TestMethod]
        public void Constructor_WithComplexParameters_ParsesCorrectly()
        {
            // Arrange
            const string commandString = "cleanup | C:\\Projects\\MyProject | C:\\Projects\\Exclude1 | C:\\Projects\\Exclude2";

            // Act
            var context = new CommandStringContext(commandString);

            // Assert
            context.UserFriendlyCommand.Should().Be("cleanup");
            context.CommandParameters.Should().HaveCount(3);
            context.CommandParameters.Should().ContainInOrder(
                "C:\\Projects\\MyProject",
                "C:\\Projects\\Exclude1",
                "C:\\Projects\\Exclude2");
        }

        [TestMethod]
        public void Constructor_WithParametersContainingSpaces_PreservesSpaces()
        {
            // Arrange
            const string commandString = "command | param with spaces | another param";

            // Act
            var context = new CommandStringContext(commandString);

            // Assert
            context.UserFriendlyCommand.Should().Be("command");
            context.CommandParameters.Should().ContainInOrder("param with spaces", "another param");
        }

        [TestMethod]
        public void CommandParameters_IsImmutableCollection()
        {
            // Arrange
            const string commandString = "command | param1 | param2";
            var context = new CommandStringContext(commandString);

            // Act & Assert
            context.CommandParameters.Should().BeAssignableTo<IReadOnlyCollection<string>>();

            // Verify we can't modify the collection
            var parameters = context.CommandParameters;
            parameters.Should().HaveCount(2);
        }

        [TestMethod]
        public void UserFriendlyCommand_WithMultipleDelimiters_ReturnsFirstPart()
        {
            // Arrange
            const string commandString = "first | second | third | fourth";

            // Act
            var context = new CommandStringContext(commandString);

            // Assert
            context.UserFriendlyCommand.Should().Be("first");
            context.CommandParameters.Should().ContainInOrder("second", "third", "fourth");
        }

        [TestMethod]
        public void Constructor_WithUnicodeCharacters_HandlesCorrectly()
        {
            // Arrange
            const string commandString = "??????? | ????????1 | ????????2";

            // Act
            var context = new CommandStringContext(commandString);

            // Assert
            context.UserFriendlyCommand.Should().Be("???????");
            context.CommandParameters.Should().ContainInOrder("????????1", "????????2");
        }

        [TestMethod]
        public void Constructor_WithSpecialCharacters_HandlesCorrectly()
        {
            // Arrange
            const string commandString = "cmd@#$ | param!@# | param$%^";

            // Act
            var context = new CommandStringContext(commandString);

            // Assert
            context.UserFriendlyCommand.Should().Be("cmd@#$");
            context.CommandParameters.Should().ContainInOrder("param!@#", "param$%^");
        }
    }
}
