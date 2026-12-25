using System.Xml.Linq;
using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.Core.Attributes;
using DevEnv.CommandLib.Tests.Infrastructure;

namespace DevEnv.CommandLib.Tests
{
    [TestClass]
    public class ExtensionsTests : TestBase
    {
        #region GetDirectoryName Tests

        [TestMethod]
        public void GetDirectoryName_WithValidPath_ReturnsLastSegment()
        {
            // Arrange
            var fullPath = Path.Combine("C:", "Projects", "MyProject", "SubFolder");

            // Act
            var result = fullPath.GetDirectoryName();

            // Assert
            result.Should().Be("SubFolder");
        }

        [TestMethod]
        public void GetDirectoryName_WithTrailingSpaces_TrimsResult()
        {
            // Arrange
            var fullPath = $"C:{Path.DirectorySeparatorChar}Projects{Path.DirectorySeparatorChar}MyProject  ";

            // Act
            var result = fullPath.GetDirectoryName();

            // Assert
            result.Should().Be("MyProject");
        }

        [TestMethod]
        public void GetDirectoryName_WithNullPath_ThrowsArgumentNullException()
        {
            // Arrange
            string? nullPath = null;

            // Act & Assert
            var action = () => nullPath!.GetDirectoryName();
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void GetDirectoryName_WithSingleSegment_ReturnsSameSegment()
        {
            // Arrange
            var singleSegment = "MyFolder";

            // Act
            var result = singleSegment.GetDirectoryName();

            // Assert
            result.Should().Be("MyFolder");
        }

        #endregion

        #region GetStringBetweenCurlyBrackets Tests

        [TestMethod]
        public void GetStringBetweenCurlyBrackets_WithValidContent_ReturnsContentBetweenBrackets()
        {
            // Arrange
            var content = "Project(\"{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}\")";

            // Act
            var result = content.GetStringBetweenCurlyBrackets();

            // Assert
            result.Should().Be("FAE04EC0-301F-11D3-BF4B-00C04F79EFBC");
        }

        [TestMethod]
        public void GetStringBetweenCurlyBrackets_WithNullContent_ThrowsArgumentException()
        {
            // Arrange
            string? nullContent = null;

            // Act & Assert
            var action = () => nullContent.GetStringBetweenCurlyBrackets();
            action.Should().Throw<ArgumentException>()
                .WithMessage("*curly brackets*");
        }

        [TestMethod]
        public void GetStringBetweenCurlyBrackets_WithEmptyContent_ThrowsArgumentException()
        {
            // Arrange
            var emptyContent = "";

            // Act & Assert
            var action = () => emptyContent.GetStringBetweenCurlyBrackets();
            action.Should().Throw<ArgumentException>();
        }

        [TestMethod]
        public void GetStringBetweenCurlyBrackets_WithWhitespaceContent_ThrowsArgumentException()
        {
            // Arrange
            var whitespaceContent = "   ";

            // Act & Assert
            var action = () => whitespaceContent.GetStringBetweenCurlyBrackets();
            action.Should().Throw<ArgumentException>();
        }

        [TestMethod]
        public void GetStringBetweenCurlyBrackets_WithMissingOpenBracket_ThrowsArgumentException()
        {
            // Arrange
            var content = "content without open bracket}";

            // Act & Assert
            var action = () => content.GetStringBetweenCurlyBrackets();
            action.Should().Throw<ArgumentException>();
        }

        [TestMethod]
        public void GetStringBetweenCurlyBrackets_WithMissingCloseBracket_ThrowsArgumentException()
        {
            // Arrange
            var content = "{content without close bracket";

            // Act & Assert
            var action = () => content.GetStringBetweenCurlyBrackets();
            action.Should().Throw<ArgumentException>();
        }

        [TestMethod]
        public void GetStringBetweenCurlyBrackets_WithEmptyBrackets_ReturnsEmptyString()
        {
            // Arrange
            var content = "prefix{}suffix";

            // Act
            var result = content.GetStringBetweenCurlyBrackets();

            // Assert
            result.Should().BeEmpty();
        }

        #endregion

        #region GetProjectReferences Tests

        [TestMethod]
        public void GetProjectReferences_WithValidCsProj_ReturnsProjectReferences()
        {
            // Arrange
            var csProjXml = @"
<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include=""..\Project1\Project1.csproj"" />
    <ProjectReference Include=""..\Project2\Project2.csproj"" />
  </ItemGroup>
</Project>";
            var doc = XDocument.Parse(csProjXml);

            // Act
            var references = doc.GetProjectReferences().ToList();

            // Assert
            references.Should().HaveCount(2);
            references[0].Attribute("Include")?.Value.Should().Contain("Project1");
            references[1].Attribute("Include")?.Value.Should().Contain("Project2");
        }

        [TestMethod]
        public void GetProjectReferences_WithNoCsProj_ReturnsEmpty()
        {
            // Arrange
            var csProjXml = @"
<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
  </PropertyGroup>
</Project>";
            var doc = XDocument.Parse(csProjXml);

            // Act
            var references = doc.GetProjectReferences().ToList();

            // Assert
            references.Should().BeEmpty();
        }

        [TestMethod]
        public void GetProjectReferences_WithNullDocument_ThrowsArgumentNullException()
        {
            // Arrange
            XDocument? nullDoc = null;

            // Act & Assert
            var action = () => nullDoc!.GetProjectReferences().ToList();
            action.Should().Throw<ArgumentNullException>();
        }

        #endregion

        #region GetAllIndexes Tests

        [TestMethod]
        public void GetAllIndexes_WithMatchingElements_ReturnsCorrectIndexes()
        {
            // Arrange
            var list = new List<int> { 1, 2, 3, 2, 4, 2, 5 };

            // Act
            var indexes = list.GetAllIndexes(x => x == 2).ToList();

            // Assert
            indexes.Should().BeEquivalentTo([1, 3, 5]);
        }

        [TestMethod]
        public void GetAllIndexes_WithNoMatches_ReturnsEmpty()
        {
            // Arrange
            var list = new List<int> { 1, 3, 5, 7, 9 };

            // Act
            var indexes = list.GetAllIndexes(x => x == 2).ToList();

            // Assert
            indexes.Should().BeEmpty();
        }

        [TestMethod]
        public void GetAllIndexes_WithNullCollection_ThrowsArgumentNullException()
        {
            // Arrange
            IList<int>? nullList = null;

            // Act & Assert
            var action = () => nullList!.GetAllIndexes(x => x == 1).ToList();
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void GetAllIndexes_WithNullPredicate_ThrowsArgumentNullException()
        {
            // Arrange
            var list = new List<int> { 1, 2, 3 };

            // Act & Assert
            var action = () => list.GetAllIndexes(null!).ToList();
            action.Should().Throw<ArgumentNullException>();
        }

        [TestMethod]
        public void GetAllIndexes_WithEmptyCollection_ReturnsEmpty()
        {
            // Arrange
            var emptyList = new List<int>();

            // Act
            var indexes = emptyList.GetAllIndexes(x => x == 1).ToList();

            // Assert
            indexes.Should().BeEmpty();
        }

        #endregion

        #region GetFriendlyNames Tests

        [TestMethod]
        public void GetFriendlyNames_WithFriendlyNamesAttribute_ReturnsAttributeNames()
        {
            // Arrange
            var type = typeof(TestCommandWithAttribute);

            // Act
            var names = type.GetAliasNames().ToList();

            // Assert
            names.Should().Contain("TestAlias");
            names.Should().Contain("TestCommandWithAttribute"); // Trimmed name
        }

        [TestMethod]
        public void GetFriendlyNames_WithoutFriendlyNamesAttribute_ReturnsTrimmedName()
        {
            // Arrange
            var type = typeof(TestCommandWithoutAttribute);

            // Act
            var names = type.GetAliasNames().ToList();

            // Assert
            names.Should().ContainSingle();
            names.Should().Contain("TestCommandWithoutAttribute");
        }

        [TestMethod]
        public void GetFriendlyNames_WithNullType_ThrowsArgumentNullException()
        {
            // Arrange
            Type? nullType = null;

            // Act & Assert
            var action = () => nullType!.GetAliasNames().ToList();
            action.Should().Throw<ArgumentNullException>();
        }

        #endregion

        #region GetHelp Tests

        [TestMethod]
        public void GetHelp_WithHelpText_ReturnsHelpText()
        {
            // Arrange
            var type = typeof(TestCommandWithHelp);

            // Act
            var help = type.GetHelp();

            // Assert
            help.Should().Be("This is help text");
        }

        [TestMethod]
        public void GetHelp_WithoutHelpText_ReturnsDefaultMessage()
        {
            // Arrange
            var type = typeof(TestCommandWithoutAttribute);

            // Act
            var help = type.GetHelp();

            // Assert
            help.Should().Contain("No help available");
            help.Should().Contain("TestCommandWithout");
        }

        [TestMethod]
        public void GetHelp_WithNullType_ThrowsArgumentNullException()
        {
            // Arrange
            Type? nullType = null;

            // Act & Assert
            var action = () => nullType!.GetHelp();
            action.Should().Throw<ArgumentNullException>();
        }

        #endregion

        #region Test Helper Classes

        [Alias(names: ["TestAlias"])]
        private class TestCommandWithAttribute { }

        private class TestCommandWithoutAttribute { }

        [Alias(example: "This is help text")]
        private class TestCommandWithHelp { }

        // Class with "Command" suffix to test trimming
        private class SampleCommand { }

        // Class with "Command" prefix to test trimming
        private class CommandRunner { }

        // Class named exactly "Command" to test trimming edge case
        [Alias(example: "N/A")]
        private class SomeTestCommand { }

        #endregion

        #region GetDirectoryName - Additional Edge Cases

        [TestMethod]
        public void GetDirectoryName_WithTrailingSeparator_ReturnsEmptyString()
        {
            var fullPath = $"C:{Path.DirectorySeparatorChar}Projects{Path.DirectorySeparatorChar}MyProject{Path.DirectorySeparatorChar}";
            var result = fullPath.GetDirectoryName();
            result.Should().BeEmpty();
        }

        [TestMethod]
        public void GetDirectoryName_WithOnlySeparators_ReturnsEmptyString()
        {
            var fullPath = $"{Path.DirectorySeparatorChar}";
            var result = fullPath.GetDirectoryName();
            result.Should().BeEmpty();
        }

        #endregion

        #region GetStringBetweenCurlyBrackets - Additional Edge Cases

        [TestMethod]
        public void GetStringBetweenCurlyBrackets_WithNestedBrackets_ReturnsFirstLevelContent()
        {
            var content = "outer{inner{nested}}rest";
            var result = content.GetStringBetweenCurlyBrackets();
            result.Should().Be("inner{nested");
        }

        [TestMethod]
        public void GetStringBetweenCurlyBrackets_WithMultiplePairs_ReturnsFirstPairContent()
        {
            var content = "{first}{second}";
            var result = content.GetStringBetweenCurlyBrackets();
            result.Should().Be("first");
        }

        #endregion

        #region GetFriendlyNames - Additional Tests

        [TestMethod]
        public void GetFriendlyNames_WithCommandSuffixInTypeName_TrimsSuffix()
        {
            var type = typeof(SampleCommand);
            var names = type.GetAliasNames().ToList();
            names.Should().Contain("Sample");
        }

        #endregion

        #region GetHelp - Additional Tests

        [TestMethod]
        public void GetHelp_WithNAHelpText_ReturnsDefaultMessage()
        {
            var type = typeof(SomeTestCommand);
            var help = type.GetHelp();
            help.Should().Contain("No help available");
        }

        #endregion

        #region GetProjectReferences - Additional Edge Cases

        [TestMethod]
        public void GetProjectReferences_WithMixedItemGroups_ReturnsOnlyProjectReferences()
        {
            var csProjXml = @"
<Project Sdk=""Microsoft.NET.Sdk"">
  <ItemGroup>
    <PackageReference Include=""Newtonsoft.Json"" Version=""13.0.1"" />
    <ProjectReference Include=""..\Project1\Project1.csproj"" />
  </ItemGroup>
  <ItemGroup>
    <Reference Include=""System.Data"" />
    <ProjectReference Include=""..\Project2\Project2.csproj"" />
  </ItemGroup>
</Project>";
            var doc = XDocument.Parse(csProjXml);
            var references = doc.GetProjectReferences().ToList();
            references.Should().HaveCount(2);
        }

        #endregion

        #region GetAllIndexes - Additional Edge Cases

        [TestMethod]
        public void GetAllIndexes_WithAllMatching_ReturnsAllIndexes()
        {
            var list = new List<int> { 2, 2, 2 };
            var indexes = list.GetAllIndexes(x => x == 2).ToList();
            indexes.Should().BeEquivalentTo([0, 1, 2]);
        }

        [TestMethod]
        public void GetAllIndexes_WithStringCollection_ReturnsCorrectIndexes()
        {
            var list = new List<string> { "apple", "banana", "apple", "cherry" };
            var indexes = list.GetAllIndexes(s => s == "apple").ToList();
            indexes.Should().BeEquivalentTo([0, 2]);
        }

        #endregion

        #region Legacy/Utility Tests

        [TestMethod]
        public void Extensions_FileExists_WhenFileExists()
        {
            // Arrange
            var tempFile = Path.GetTempFileName();
            File.WriteAllText(tempFile, "test content");

            try
            {
                // Act & Assert
                File.Exists(tempFile).Should().BeTrue();
            }
            finally
            {
                File.Delete(tempFile);
            }
        }

        [TestMethod]
        public void Extensions_DirectoryExists_WhenDirectoryExists()
        {
            // Arrange
            var tempDir = CreateTemporaryDirectory();

            try
            {
                // Act & Assert
                Directory.Exists(tempDir).Should().BeTrue();
            }
            finally
            {
                SafeDeleteDirectory(tempDir);
            }
        }

        #endregion
    }
}
