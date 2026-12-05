using DevEnv.CommandLib.Core.Attributes;
using DevEnv.CommandLib.Tests.Infrastructure;

namespace DevEnv.CommandLib.Tests.Attributes
{
    [TestClass]
    public class AttributesTests : TestBase
    {
        [TestMethod]
        public void FriendlyNamesAttribute_Constructor_SetsPropertiesCorrectly()
        {
            // Arrange
            const string example = "Example usage";
            var names = new[] { "Name1", "Name2", "Name3" };

            // Act
            var attribute = new AliasAttribute(example, names);

            // Assert
            attribute.HelpText.Should().Be(example);
            attribute.Names.Should().BeEquivalentTo(names);
        }

        [TestMethod]
        public void FriendlyNamesAttribute_WithNullExample_SetsHelpTextToNA()
        {
            // Arrange
            var names = new[] { "Name1", "Name2" };

            // Act
            var attribute = new AliasAttribute(null!, names);

            // Assert
            attribute.HelpText.Should().Be("N/A");
            attribute.Names.Should().BeEquivalentTo(names);
        }

        [TestMethod]
        public void FriendlyNamesAttribute_WithEmptyNames_SetsEmptyNames()
        {
            // Arrange
            const string example = "Example";
            var names = Array.Empty<string>();

            // Act
            var attribute = new AliasAttribute(example, names);

            // Assert
            attribute.HelpText.Should().Be(example);
            attribute.Names.Should().BeEmpty();
        }

        [TestMethod]
        public void TodosAttribute_Constructor_SetsPropertiesCorrectly()
        {
            // Arrange
            const string comment = "Todo 1";
            const string expiryDate = "31/12/2024";

            // Act
            var attribute = new TodoAttribute(comment, expiryDate);

            // Assert
            attribute.Comment.Should().Be(comment);
            attribute.ExpiryDate.Should().NotBeNull();
        }

        [TestMethod]
        public void TodosAttribute_WithoutExpiryDate_SetsCommentOnly()
        {
            // Arrange
            const string comment = "Todo without expiry";

            // Act
            var attribute = new TodoAttribute(comment);

            // Assert
            attribute.Comment.Should().Be(comment);
            attribute.ExpiryDate.Should().BeNull();
        }

        [TestMethod]
        public void TodosAttribute_WithNullComment_HandlesGracefully()
        {
            // Act & Assert
            var action = () => new TodoAttribute(null!);
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void FriendlyNamesAttribute_CanBeAppliedToClass()
        {
            // Arrange
            var type = typeof(TestClassWithFriendlyNames);

            // Act
            var attribute = type.GetCustomAttributes(typeof(AliasAttribute), false)
                .Cast<AliasAttribute>()
                .FirstOrDefault();

            // Assert
            attribute.Should().NotBeNull();
            attribute!.HelpText.Should().Contain("test example");
            attribute.Names.Should().Contain("TestName1");
            attribute.Names.Should().Contain("TestName2");
        }

        [TestMethod]
        public void TodosAttribute_CanBeAppliedToClass()
        {
            // Arrange
            var type = typeof(TestClassWithTodos);

            // Act
            var attribute = type.GetCustomAttributes(typeof(TodoAttribute), false)
                .Cast<TodoAttribute>()
                .FirstOrDefault();

            // Assert
            attribute.Should().NotBeNull();
            attribute!.Comment.Should().Be("Implement feature X");
        }

        [TestMethod]
        public void TodosAttribute_CanBeAppliedToMethod()
        {
            // Arrange
            var method = typeof(TestClassWithAttributes).GetMethod(nameof(TestClassWithAttributes.TestMethodWithTodos));

            // Act
            var attribute = method?.GetCustomAttributes(typeof(TodoAttribute), false)
                .Cast<TodoAttribute>()
                .FirstOrDefault();

            // Assert
            attribute.Should().NotBeNull();
            attribute!.Comment.Should().Be("Optimize this method");
        }

        [TestMethod]
        public void FriendlyNamesAttribute_WithMultipleNames_ReturnsAllNames()
        {
            // Arrange
            var names = new[] { "Name1", "Name2", "Name3", "Name4", "Name5" };
            var attribute = new AliasAttribute("example", names);

            // Act & Assert
            attribute.Names.Should().HaveCount(5);
            attribute.Names.Should().ContainInOrder(names);
        }

        [TestMethod]
        public void TodosAttribute_WithMultipleTodos_ReturnsAllTodos()
        {
            // Test that multiple TodoAttribute can be applied to the same target
            // This replaces the previous test for the Todos property
            var type = typeof(TestClassWithMultipleTodos);

            // Act
            var todoAttributes = type.GetCustomAttributes(typeof(TodoAttribute), false)
                .Cast<TodoAttribute>()
                .ToArray();

            // Assert
            todoAttributes.Should().HaveCount(3);
            todoAttributes.Select(t => t.Comment).Should().ContainInOrder("Todo 1", "Todo 2", "Todo 3");
        }

        [TestMethod]
        public void Attributes_CanBeCombinedOnSameTarget()
        {
            // Arrange
            var type = typeof(TestClassWithBothAttributes);

            // Act
            var friendlyNamesAttribute = type.GetCustomAttributes(typeof(AliasAttribute), false)
                .Cast<AliasAttribute>()
                .FirstOrDefault();

            var todosAttribute = type.GetCustomAttributes(typeof(TodoAttribute), false)
                .Cast<TodoAttribute>()
                .FirstOrDefault();

            // Assert
            friendlyNamesAttribute.Should().NotBeNull();
            todosAttribute.Should().NotBeNull();

            friendlyNamesAttribute!.Names.Should().Contain("CombinedTest");
            todosAttribute!.Comment.Should().Be("Complete implementation");
        }

        // Test classes for attribute testing
        [Alias("This is a test example", "TestName1", "TestName2")]
        private class TestClassWithFriendlyNames
        {
        }

        [Todo("Implement feature X")]
        private class TestClassWithTodos
        {
        }

        [Alias("Combined test example", "CombinedTest")]
        [Todo("Complete implementation")]
        private class TestClassWithBothAttributes
        {
        }

        [Todo("Todo 1")]
        [Todo("Todo 2")]
        [Todo("Todo 3")]
        private class TestClassWithMultipleTodos
        {
        }

        private class TestClassWithAttributes
        {
            public void TestMethod()
            {
            }

            [Todo("Optimize this method")]
            public void TestMethodWithTodos()
            {
            }
        }

        #region TodoAttribute - Extended Property Tests

        [TestMethod]
        public void TodosAttribute_WithAllParameters_SetsAllProperties()
        {
            var attribute = new TodoAttribute("Full TODO", "31/12/2030", TodoPriority.CRITICAL, "TASK-456", "developer@test.com");

            attribute.Comment.Should().Be("Full TODO");
            attribute.Priority.Should().Be(TodoPriority.CRITICAL);
            attribute.TaskId.Should().Be("TASK-456");
            attribute.AssignedTo.Should().Be("developer@test.com");
            attribute.ExpiryDate.Should().NotBeNull();
            attribute.HasSprintTracking.Should().BeTrue();
        }

        [TestMethod]
        public void TodosAttribute_WithoutTaskId_HasSprintTrackingIsFalse()
        {
            var attribute = new TodoAttribute("Simple TODO", "31/12/2030");
            attribute.HasSprintTracking.Should().BeFalse();
            attribute.TaskId.Should().BeNull();
            attribute.AssignedTo.Should().BeNull();
        }

        [TestMethod]
        public void TodosAttribute_IsExpired_WhenDateInPast_ReturnsTrue()
        {
            var attribute = new TodoAttribute("Expired TODO", "01/01/2020");
            attribute.IsExpired.Should().BeTrue();
        }

        [TestMethod]
        public void TodosAttribute_IsExpired_WhenDateInFuture_ReturnsFalse()
        {
            var attribute = new TodoAttribute("Future TODO", "31/12/2099");
            attribute.IsExpired.Should().BeFalse();
        }

        [TestMethod]
        public void TodosAttribute_IsExpired_WhenNoExpiryDate_ReturnsFalse()
        {
            var attribute = new TodoAttribute("No date TODO");
            attribute.IsExpired.Should().BeFalse();
        }

        [TestMethod]
        public void TodosAttribute_IsExpiringSoon_WhenWithin7Days_ReturnsTrue()
        {
            var soonDate = DateTime.UtcNow.AddDays(3).ToString("dd/MM/yyyy");
            var attribute = new TodoAttribute("Expiring soon TODO", soonDate);
            attribute.IsExpiringSoon.Should().BeTrue();
        }

        [TestMethod]
        public void TodosAttribute_IsExpiringSoon_WhenFarInFuture_ReturnsFalse()
        {
            var attribute = new TodoAttribute("Far future TODO", "31/12/2099");
            attribute.IsExpiringSoon.Should().BeFalse();
        }

        [TestMethod]
        public void TodosAttribute_IsExpiringSoon_WhenAlreadyExpired_ReturnsFalse()
        {
            var attribute = new TodoAttribute("Expired TODO", "01/01/2020");
            attribute.IsExpiringSoon.Should().BeFalse();
        }

        [TestMethod]
        public void TodosAttribute_DaysUntilExpiry_WhenExpired_ReturnsNegative()
        {
            var attribute = new TodoAttribute("Expired TODO", "01/01/2020");
            attribute.DaysUntilExpiry.Should().BeNegative();
        }

        [TestMethod]
        public void TodosAttribute_DaysUntilExpiry_WhenFuture_ReturnsPositive()
        {
            var attribute = new TodoAttribute("Future TODO", "31/12/2099");
            attribute.DaysUntilExpiry.Should().BePositive();
        }

        [TestMethod]
        public void TodosAttribute_DaysUntilExpiry_WhenNoDate_ReturnsMaxValue()
        {
            var attribute = new TodoAttribute("No date TODO");
            attribute.DaysUntilExpiry.Should().Be(int.MaxValue);
        }

        [TestMethod]
        public void TodosAttribute_WithInvalidDateFormat_ExpiryDateIsNull()
        {
            var attribute = new TodoAttribute("Bad date TODO", "not-a-date");
            attribute.ExpiryDate.Should().BeNull();
        }

        [TestMethod]
        public void TodosAttribute_Priority_DefaultsToNormal()
        {
            var attribute = new TodoAttribute("Default priority TODO");
            attribute.Priority.Should().Be(TodoPriority.NORMAL);
        }

        [TestMethod]
        [DataRow(TodoPriority.LOW)]
        [DataRow(TodoPriority.NORMAL)]
        [DataRow(TodoPriority.HIGH)]
        [DataRow(TodoPriority.CRITICAL)]
        public void TodosAttribute_Priority_AllValuesSupported(TodoPriority priority)
        {
            var attribute = new TodoAttribute("Priority TODO", priority: priority);
            attribute.Priority.Should().Be(priority);
        }

        [TestMethod]
        public void TodosAttribute_WithEmptyExpiryDate_ExpiryDateIsNull()
        {
            var attribute = new TodoAttribute("Empty date", "");
            attribute.ExpiryDate.Should().BeNull();
        }

        [TestMethod]
        public void TodosAttribute_WithWhitespaceExpiryDate_ExpiryDateIsNull()
        {
            var attribute = new TodoAttribute("Whitespace date", "   ");
            attribute.ExpiryDate.Should().BeNull();
        }

        #endregion

        #region AliasAttribute - Extended Tests

        [TestMethod]
        public void FriendlyNamesAttribute_ContainsName_WithExistingName_ReturnsTrue()
        {
            var attribute = new AliasAttribute("example", "Name1", "Name2");
            attribute.ContainsName("Name1").Should().BeTrue();
        }

        [TestMethod]
        public void FriendlyNamesAttribute_ContainsName_CaseInsensitive_ReturnsTrue()
        {
            var attribute = new AliasAttribute("example", "TestName");
            attribute.ContainsName("testname").Should().BeTrue();
        }

        [TestMethod]
        public void FriendlyNamesAttribute_ContainsName_WithNonExistingName_ReturnsFalse()
        {
            var attribute = new AliasAttribute("example", "Name1");
            attribute.ContainsName("NonExistent").Should().BeFalse();
        }

        [TestMethod]
        public void FriendlyNamesAttribute_ContainsName_WithNullOrEmpty_ReturnsFalse()
        {
            var attribute = new AliasAttribute("example", "Name1");
            attribute.ContainsName(null!).Should().BeFalse();
            attribute.ContainsName("").Should().BeFalse();
            attribute.ContainsName("   ").Should().BeFalse();
        }

        [TestMethod]
        public void FriendlyNamesAttribute_WithDuplicateNames_DeduplicatesNames()
        {
            var attribute = new AliasAttribute("example", "Name1", "Name1", "Name2");
            attribute.Names.Should().HaveCount(2);
            attribute.Names.Should().Contain("Name1");
            attribute.Names.Should().Contain("Name2");
        }

        [TestMethod]
        public void FriendlyNamesAttribute_WithWhitespaceOnlyNames_FiltersThemOut()
        {
            var attribute = new AliasAttribute("example", "Name1", "   ", "", "Name2");
            attribute.Names.Should().HaveCount(2);
            attribute.Names.Should().Contain("Name1");
            attribute.Names.Should().Contain("Name2");
        }

        [TestMethod]
        public void FriendlyNamesAttribute_NamesAreTrimmed()
        {
            var attribute = new AliasAttribute("example", "  Name1  ", "  Name2  ");
            attribute.Names.Should().Contain("Name1");
            attribute.Names.Should().Contain("Name2");
        }

        [TestMethod]
        public void FriendlyNamesAttribute_WithEmptyExample_HelpTextIsNA()
        {
            var attribute = new AliasAttribute("", "Name1");
            attribute.HelpText.Should().Be("N/A");
        }

        [TestMethod]
        public void FriendlyNamesAttribute_WithWhitespaceExample_HelpTextIsNA()
        {
            var attribute = new AliasAttribute("   ", "Name1");
            attribute.HelpText.Should().Be("N/A");
        }

        #endregion
    }
}
