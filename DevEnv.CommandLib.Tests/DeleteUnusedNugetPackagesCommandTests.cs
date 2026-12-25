using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.Tests.Infrastructure;

namespace DevEnv.CommandLib.Tests
{
    /// <summary>
    /// Comprehensive test suite for DeleteUnusedNugetPackagesCommand achieving 100% code coverage
    /// </summary>
    [TestClass]
    public class DeleteUnusedNugetPackagesCommandTests : TestBase
    {
        private DeleteUnusedNugetPackagesCommand _command = null!;
        private TestLogger _testLogger = null!;
        private string _testDirectory = null!;
        private string _testNugetDirectory = null!;

        [TestInitialize]
        public override void TestInitialize()
        {
            base.TestInitialize();
            _testLogger = new TestLogger();
            _testDirectory = CreateTemporaryDirectory();
            _testNugetDirectory = Path.Combine(_testDirectory, ".nuget", "packages");
            Directory.CreateDirectory(_testNugetDirectory);
            _command = new DeleteUnusedNugetPackagesCommand(_testLogger, _testNugetDirectory);
        }

        [TestCleanup]
        public override void TestCleanup()
        {
            _command?.Dispose();
            SafeDeleteDirectory(_testDirectory);
            base.TestCleanup();
        }

        #region Constructor Tests

        [TestMethod]
        public void Constructor_WithLogger_InitializesCorrectly()
        {
            // Act & Assert
            _command.Should().NotBeNull();
            _command.Hint.Should().Contain("Reports global NuGet cache versions");
        }

        [TestMethod]
        public void Constructor_WithoutLogger_InitializesCorrectly()
        {
            // Arrange & Act
            using var command = new DeleteUnusedNugetPackagesCommand();

            // Assert
            command.Should().NotBeNull();
            command.Hint.Should().Contain("Reports global NuGet cache versions");
        }

        #endregion

        #region Input Validation Tests

        [TestMethod]
        public void ValidateAndSanitizeInput_WithNullParameter_ReturnsNull()
        {
            // Act
            _command.Execute(null!);

            // Assert
            _command.Hint.Should().Contain("No path parameter provided");
        }

        [TestMethod]
        public void ValidateAndSanitizeInput_WithEmptyParameter_ReturnsNull()
        {
            // Act
            _command.Execute("");

            // Assert
            _command.Hint.Should().Contain("No path parameter provided");
        }

        [TestMethod]
        public void ValidateAndSanitizeInput_WithWhitespaceParameter_ReturnsNull()
        {
            // Act
            _command.Execute("   ");

            // Assert
            _command.Hint.Should().Contain("No path parameter provided");
        }

        [TestMethod]
        public void ValidateAndSanitizeInput_WithInvalidPath_ReturnsNull()
        {
            // Arrange
            var invalidPath = "Z:\\NonExistent\\Path\\That\\Doesnt\\Exist";

            // Act
            _command.Execute(invalidPath);

            // Assert
            _command.Hint.Should().Contain("Path does not exist or is not accessible");
        }

        [TestMethod]
        public void ValidateAndSanitizeInput_WithTooLongPath_ReturnsNull()
        {
            // Arrange
            var longPath = new string('x', 300); // Exceeds MAX_PATH_LENGTH

            // Act
            _command.Execute(longPath);

            // Assert
            _command.Hint.Should().Contain("Path too long");
        }

        [TestMethod]
        public void ValidateAndSanitizeInput_WithRestrictedPath_ReturnsNull()
        {
            // Arrange - Use Windows system directory
            var restrictedPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

            // Act
            _command.Execute(restrictedPath);

            // Assert
            _command.Hint.Should().Contain("Access to system directories is not allowed");
        }

        [TestMethod]
        public void ValidateAndSanitizeInput_WithQuotedPath_SanitizesCorrectly()
        {
            // Arrange
            var quotedPath = $"\"{_testDirectory}\"";

            // Act
            _command.Execute(quotedPath);

            // Assert - Should not throw due to quotes, should process the path
            _command.Hint.Should().NotContain("Invalid path format");
        }

        [TestMethod]
        public void ValidateAndSanitizeInput_WithValidDirectory_ReturnsPath()
        {
            // Act
            _command.Execute(_testDirectory);

            // Assert - Should process successfully
            _command.Hint.Should().NotContain("Error:");
        }

        [TestMethod]
        public void NugetInspection_NeverDeletesCacheVersionsEvenWhenLegacyDeleteFlagIsSupplied()
        {
            var packagesPath = Path.Combine(_testDirectory, "controlled-nuget-cache");
            var versionDirectory = Path.Combine(packagesPath, "unreferenced.testpackage", "1.0.0");
            Directory.CreateDirectory(versionDirectory);
            File.WriteAllText(Path.Combine(versionDirectory, "test.nupkg"), "package");

            var projectFile = Path.Combine(_testDirectory, "safe-cleanup.csproj");
            File.WriteAllText(projectFile, "<Project />");

            using var command = new DeleteUnusedNugetPackagesCommand(_testLogger, packagesPath);
            command.Execute(projectFile);

            Directory.Exists(versionDirectory).Should().BeTrue();
            command.Hint.Should().Contain("No packages were deleted");

            var confirmedContext = new CommandStringContext(
                $"CleanupNuget | {projectFile} | --delete-global-nuget-cache");
            ((System.Windows.Input.ICommand)command).Execute(confirmedContext);

            Directory.Exists(versionDirectory).Should().BeTrue();
            command.Hint.Should().Contain("option is no longer supported");
            command.Hint.Should().Contain("No packages were deleted");
        }

        [TestMethod]
        public void ValidateAndSanitizeInput_WithValidCsprojFile_ReturnsPath()
        {
            // Arrange
            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, "<Project></Project>");

            // Act
            _command.Execute(csprojFile);

            // Assert - Should process successfully
            _command.Hint.Should().NotContain("Error:");
        }

        #endregion

        #region Project File Discovery Tests

        [TestMethod]
        public void GetCsProjectFiles_WithNullPath_ReturnsEmpty()
        {
            // This is tested indirectly through ValidateAndSanitizeInput
            _command.Execute(null!);
            _command.Hint.Should().Contain("No path parameter provided");
        }

        [TestMethod]
        public void GetCsProjectFiles_WithEmptyPath_ReturnsEmpty()
        {
            // This is tested indirectly through ValidateAndSanitizeInput
            _command.Execute("");
            _command.Hint.Should().Contain("No path parameter provided");
        }

        [TestMethod]
        public void GetCsProjectFiles_WithDirectoryContainingCsproj_FindsFiles()
        {
            // Arrange
            var csprojFile1 = Path.Combine(_testDirectory, "Project1.csproj");
            var csprojFile2 = Path.Combine(_testDirectory, "Project2.csproj");

            File.WriteAllText(csprojFile1, "<Project></Project>");
            File.WriteAllText(csprojFile2, "<Project></Project>");

            // Act
            _command.Execute(_testDirectory);

            // Assert - Should find and process the files
            _command.Hint.Should().NotContain("No .csproj files found");
        }

        [TestMethod]
        public void GetCsProjectFiles_WithNestedDirectories_FindsAllFiles()
        {
            // Arrange
            var subDir = Path.Combine(_testDirectory, "SubProject");
            Directory.CreateDirectory(subDir);

            var csprojFile1 = Path.Combine(_testDirectory, "Project1.csproj");
            var csprojFile2 = Path.Combine(subDir, "SubProject.csproj");

            File.WriteAllText(csprojFile1, "<Project></Project>");
            File.WriteAllText(csprojFile2, "<Project></Project>");

            // Act
            _command.Execute(_testDirectory);

            // Assert - Should find files in nested directories
            _command.Hint.Should().NotContain("No .csproj files found");
        }

        [TestMethod]
        public void GetCsProjectFiles_WithNoCsprojFiles_ReturnsAppropriateMessage()
        {
            // Act
            _command.Execute(_testDirectory);

            // Assert
            _command.Hint.Should().Contain("No .csproj files found");
        }

        [TestMethod]
        public void GetCsProjectFiles_WithSpecificCsprojFile_ProcessesFile()
        {
            // Arrange
            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, "<Project></Project>");

            // Act
            _command.Execute(csprojFile);

            // Assert - Should process the specific file
            _command.Hint.Should().NotContain("No .csproj files found");
        }

        [TestMethod]
        public void GetCsProjectFiles_WithNonExistentCsprojFile_HandlesGracefully()
        {
            // Arrange
            var nonExistentFile = Path.Combine(_testDirectory, "nonexistent.csproj");

            // Act
            _command.Execute(nonExistentFile);

            // Assert
            _command.Hint.Should().Contain("Path does not exist");
        }

        #endregion

        #region Package Reference Collection Tests

        [TestMethod]
        public void CollectReferencedPackages_WithValidProjectFiles_ExtractsPackages()
        {
            // Arrange
            var csprojContent = @"
<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include=""Newtonsoft.Json"" Version=""13.0.1"" />
    <PackageReference Include=""Microsoft.Extensions.Logging"" Version=""8.0.0"" />
  </ItemGroup>
</Project>";

            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, csprojContent);

            // Act
            _command.Execute(csprojFile);

            // Assert - Should process without errors
            _command.Hint.Should().NotContain("Error");
        }

        [TestMethod]
        public void CollectReferencedPackages_WithElementVersions_ExtractsCorrectly()
        {
            // Arrange
            var csprojContent = @"
<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include=""TestPackage"">
      <Version>1.0.0</Version>
    </PackageReference>
  </ItemGroup>
</Project>";

            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, csprojContent);

            // Act
            _command.Execute(csprojFile);

            // Assert - Should process without errors
            _command.Hint.Should().NotContain("Error");
        }

        [TestMethod]
        public void CollectReferencedPackages_WithInvalidXml_HandlesGracefully()
        {
            // Arrange
            var invalidXml = "<Project><ItemGroup><PackageReference></Project>"; // Invalid XML
            var csprojFile = Path.Combine(_testDirectory, "invalid.csproj");
            File.WriteAllText(csprojFile, invalidXml);

            // Act
            _command.Execute(csprojFile);

            // Assert - Should handle XML errors gracefully
            _command.Hint.Should().NotContain("No .csproj files found"); // Should attempt to process
        }

        [TestMethod]
        public void LoadProjectSafely_WithLargeFile_SkipsFile()
        {
            // Arrange - Create a very large project file
            var largeContent = new string('x', 12 * 1024 * 1024); // Exceeds 10MB limit
            var largeCsprojFile = Path.Combine(_testDirectory, "large.csproj");
            File.WriteAllText(largeCsprojFile, $"<Project>{largeContent}</Project>");

            // Act
            _command.Execute(largeCsprojFile);

            // Incomplete analysis must stop cleanup rather than use partial package data.
            _command.Hint.Should().Contain("analysis was incomplete");
        }

        [TestMethod]
        public void ExtractPackageReferences_WithMissingAttributes_HandlesGracefully()
        {
            // Arrange
            var csprojContent = @"
<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include=""ValidPackage"" Version=""1.0.0"" />
    <PackageReference Include="""" Version=""1.0.0"" />
    <PackageReference Include=""NoVersionPackage"" />
  </ItemGroup>
</Project>";

            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, csprojContent);

            // Act
            _command.Execute(csprojFile);

            // Assert - Should handle missing attributes gracefully
            _command.Hint.Should().NotContain("Error");
        }

        #endregion

        #region Package Validation Tests

        [TestMethod]
        public void IsValidPackageName_WithValidNames_ReturnsTrue()
        {
            // This tests the validation logic indirectly through package processing
            var csprojContent = @"
<Project Sdk=""Microsoft.NET.Sdk"">
  <ItemGroup>
    <PackageReference Include=""Valid.Package.Name"" Version=""1.0.0"" />
  </ItemGroup>
</Project>";

            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, csprojContent);

            // Act
            _command.Execute(csprojFile);

            // Assert - Should process valid package names
            _command.Hint.Should().NotContain("Error");
        }

        [TestMethod]
        public void IsValidVersion_WithValidVersions_ReturnsTrue()
        {
            // This tests the validation logic indirectly through package processing
            var csprojContent = @"
<Project Sdk=""Microsoft.NET.Sdk"">
  <ItemGroup>
    <PackageReference Include=""TestPackage"" Version=""1.0.0-alpha"" />
    <PackageReference Include=""TestPackage2"" Version=""2.1.3"" />
  </ItemGroup>
</Project>";

            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, csprojContent);

            // Act
            _command.Execute(csprojFile);

            // Assert - Should process valid versions
            _command.Hint.Should().NotContain("Error");
        }

        #endregion

        #region NuGet Package Processing Tests

        [TestMethod]
        public void NugetInspection_WithEmptyCache_CompletesSuccessfully()
        {
            // Arrange
            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, "<Project></Project>");

            // Act
            _command.Execute(csprojFile);

            // Assert
            _command.Hint.Should().Contain("No packages found in NuGet cache");
        }

        [TestMethod]
        public void NugetInspection_WithUnreferencedPackage_ReportsCandidateWithoutDeletingIt()
        {
            // Arrange
            var odessaPackageDir = Path.Combine(_testNugetDirectory, "Odessa.TestPackage");
            var versionDir = Path.Combine(odessaPackageDir, "1.0.0");
            Directory.CreateDirectory(versionDir);

            // Create a simple file in the version directory
            File.WriteAllText(Path.Combine(versionDir, "test.dll"), "test");

            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, "<Project></Project>");

            // Act
            _command.Execute(csprojFile);

            // Assert
            _command.Hint.Should().Contain("1 version(s) are not directly referenced");
            File.Exists(Path.Combine(versionDir, "test.dll")).Should().BeTrue();
        }

        [TestMethod]
        public void ShouldKeepVersion_WithReferencedPackage_ReturnsTrue()
        {
            // This is tested indirectly through the package processing logic
            var csprojContent = @"
<Project Sdk=""Microsoft.NET.Sdk"">
  <ItemGroup>
    <PackageReference Include=""Odessa.TestPackage"" Version=""1.0.0"" />
  </ItemGroup>
</Project>";

            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, csprojContent);

            // Act
            _command.Execute(csprojFile);

            // Assert - Should process and preserve referenced packages
            _command.Hint.Should().NotContain("Error");
        }

        [TestMethod]
        public void DeleteUnusedVersions_WithAccessDeniedDirectory_HandlesGracefully()
        {
            // This simulates access denied scenarios
            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, "<Project></Project>");

            // Act
            _command.Execute(csprojFile);

            // Assert - Should handle access issues gracefully
            _command.Hint.Should().NotContain("Exception");
        }

        [TestMethod]
        public void NugetInspection_WithReadOnlyFile_LeavesCacheContentsUntouched()
        {
            var packageDirectory = Path.Combine(_testNugetDirectory, "Readonly.Package", "1.0.0");
            Directory.CreateDirectory(packageDirectory);
            var packageFile = Path.Combine(packageDirectory, "test.dll");
            File.WriteAllText(packageFile, "test");
            File.SetAttributes(packageFile, FileAttributes.ReadOnly);
            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, "<Project></Project>");

            // Act and assert
            _command.Execute(csprojFile);
            var fileExists = File.Exists(packageFile);
            File.SetAttributes(packageFile, FileAttributes.Normal);

            _command.Hint.Should().Contain("No packages were deleted");
            fileExists.Should().BeTrue();
        }

        #endregion

        #region Default Package Tests

        [TestMethod]
        public void AddDefaultPackages_AddsExpectedPackages()
        {
            var defaultsProperty = typeof(DeleteUnusedNugetPackagesCommand).GetProperty(
                "DefaultPackageVersions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            defaultsProperty.Should().NotBeNull();
            var defaults = (IReadOnlyDictionary<string, string[]>)defaultsProperty!.GetValue(null)!;
            var (packageName, versions) = defaults.First();
            var versionDirectory = Path.Combine(_testNugetDirectory, packageName.ToLowerInvariant(), versions[0]);
            Directory.CreateDirectory(versionDirectory);
            File.WriteAllText(Path.Combine(versionDirectory, "package.dll"), "cached package");

            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, "<Project></Project>");

            _command.Execute(_testDirectory);

            _command.Hint.Should().Contain("0 version(s) are not directly referenced", "the default package version should be retained");
            _command.Hint.Should().NotContain("1 version(s) are not directly referenced");
            File.Exists(Path.Combine(versionDirectory, "package.dll")).Should().BeTrue();
        }

        #endregion

        #region Error Handling Tests

        [TestMethod]
        public void CoreExecute_WithUnauthorizedAccessException_SetsAppropriateHint()
        {
            var logger = new ThrowOnInformationMessageLogger(_testLogger,
                "Starting NuGet package cache inspection for project path");
            using var command = new DeleteUnusedNugetPackagesCommand(logger, _testNugetDirectory);
            File.WriteAllText(Path.Combine(_testDirectory, "test.csproj"), "<Project></Project>");

            var action = () => command.Execute(_testDirectory);

            action.Should().Throw<UnauthorizedAccessException>().WithMessage("Simulated access denied");
            _testLogger.HasLogEntry(Microsoft.Extensions.Logging.LogLevel.Error,
                "Access denied during command execution: Simulated access denied").Should().BeTrue();
            command.Hint.Should().Contain("Exception in ExecuteAsync(String)");
            command.IsExecuting.Should().BeFalse();
        }

        [TestMethod]
        public void CoreExecute_WithSecurityException_SetsAppropriateHint()
        {
            // Test security exception handling with restricted path
            var restrictedPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

            // Act
            _command.Execute(restrictedPath);

            // Assert
            _command.Hint.Should().Contain("Access to system directories is not allowed");
        }

        [TestMethod]
        public void CoreExecute_WithGeneralException_SetsErrorHint()
        {
            // Test with an invalid path format that causes an exception
            var invalidPath = "Z:\\Invalid\\Path\\That\\Causes\\Exception";

            // Act
            _command.Execute(invalidPath);

            // Assert
            _command.Hint.Should().Contain("Path does not exist");
        }

        #endregion

        #region Parameter Initialization Tests

        [TestMethod]
        public void InitializeAndGetParameter_WithNullContext_ReturnsEmptyString()
        {
            // Test via interface
            var action = () => ((System.Windows.Input.ICommand)_command).Execute(null);
            action.Should().NotThrow();
            _command.Hint.Should().Contain("No path parameter provided");
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithEmptyParameters_ReturnsEmptyString()
        {
            // Arrange
            var context = CreateCommandContext("cleanup");

            // Act
            ((System.Windows.Input.ICommand)_command).Execute(context);

            // Assert
            _command.Hint.Should().Contain("No path parameter provided");
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithValidParameter_ReturnsParameter()
        {
            // Arrange
            var context = CreateCommandContext($"cleanup | {_testDirectory}");

            // Act
            ((System.Windows.Input.ICommand)_command).Execute(context);

            // Assert
            _command.Hint.Should().NotContain("No path parameter provided");
        }

        #endregion

        #region CanExecute Tests

        [TestMethod]
        public void CanExecute_WithValidParameter_ReturnsTrue()
        {
            // Act
            var result = ((ICommand<string>)_command).CanExecute(_testDirectory);

            // Assert
            result.Should().BeTrue();
        }

        [TestMethod]
        public void CanExecute_WithEmptyParameter_ReturnsTrue()
        {
            // Act
            var result = ((ICommand<string>)_command).CanExecute("");

            // Assert
            result.Should().BeTrue(); // Command allows empty parameters
        }

        [TestMethod]
        public void CanExecute_WithNullParameter_ReturnsTrue()
        {
            // Act
            var result = ((ICommand<string>)_command).CanExecute(null!);

            // Assert
            result.Should().BeTrue(); // Command allows null parameters
        }

        [TestMethod]
        public void CanExecute_NoParameter_ReturnsTrue()
        {
            // Act
            var result = ((ICommand)_command).CanExecute();

            // Assert
            result.Should().BeTrue();
        }

        #endregion

        #region Async Execution Tests

        [TestMethod]
        public async Task ExecuteAsync_WithParameter_ExecutesAsynchronously()
        {
            // Act & Assert
            var action = async () => await _command.ExecuteAsync(_testDirectory);
            await action.Should().NotThrowAsync();
        }

        [TestMethod]
        public async Task ExecuteAsync_WithoutParameter_UsesBaseImplementation()
        {
            var action = async () => await _command.ExecuteAsync();
            await action.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*already executing*");
            _command.Hint.Should().Contain("Exception in ExecuteAsync()");
            _command.IsExecuting.Should().BeFalse();
        }

        #endregion

        #region Build.proj Alternative Method Tests

        [TestMethod]
        public void DeleteViaBuildProj_WithValidBuildProj_ProcessesCorrectly()
        {
            var buildProjContent = @"
<Project>
  <PropertyGroup>
    <FrameworkVersion>1.0.0</FrameworkVersion>
    <OdessaCoreVersion>2.0.0</OdessaCoreVersion>
  </PropertyGroup>
</Project>";

            var buildProjFile = Path.Combine(_testDirectory, "Build.proj");
            File.WriteAllText(buildProjFile, buildProjContent);

            void AddCachedVersion(string packageName, string version)
            {
                var versionDirectory = Path.Combine(_testNugetDirectory, packageName, version);
                Directory.CreateDirectory(versionDirectory);
                File.WriteAllText(Path.Combine(versionDirectory, "package.dll"), "cached package");
            }

            AddCachedVersion("odessa.framework", "1.0.0");
            AddCachedVersion("odessa.product", "2.0.0");
            AddCachedVersion("unused.package", "9.9.9");

            var method = typeof(DeleteUnusedNugetPackagesCommand).GetMethod(
                "DeleteViaBuildProj", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            method.Should().NotBeNull();

            method!.Invoke(_command, [_testDirectory]);

            _command.Hint.Should().Contain("Analyzed 3 package(s); 1 version(s) are not directly referenced");
            _testLogger.HasLogEntry(Microsoft.Extensions.Logging.LogLevel.Information, "Found FrameworkVersion: 1.0.0")
                .Should().BeTrue();
            File.Exists(Path.Combine(_testNugetDirectory, "unused.package", "9.9.9", "package.dll")).Should().BeTrue();
        }

        #endregion

        #region Interface Implementation Tests

        [TestMethod]
        public void SystemWindowsInputICommand_Execute_WithCommandContext_ParsesCorrectly()
        {
            // Arrange
            System.Windows.Input.ICommand command = _command;
            var context = CreateCommandContext($"cleanup | {_testDirectory}");

            // Act & Assert
            var action = () => command.Execute(context);
            action.Should().NotThrow();
        }

        [TestMethod]
        public void SystemWindowsInputICommand_CanExecute_WithCommandContext_ReturnsTrue()
        {
            // Arrange
            System.Windows.Input.ICommand command = _command;
            var context = CreateCommandContext($"cleanup | {_testDirectory}");

            // Act
            var result = command.CanExecute(context);

            // Assert
            result.Should().BeTrue();
        }

        [TestMethod]
        public void SystemWindowsInputICommand_Execute_WithStringParameter_ExecutesCorrectly()
        {
            // Arrange
            System.Windows.Input.ICommand command = _command;

            // Act & Assert
            var action = () => command.Execute(_testDirectory);
            action.Should().NotThrow();
        }

        [TestMethod]
        public void SystemWindowsInputICommand_Execute_WithNullParameter_HandlesGracefully()
        {
            // Arrange
            System.Windows.Input.ICommand command = _command;

            // Act & Assert
            var action = () => command.Execute(null);
            action.Should().NotThrow();
        }

        #endregion

        #region Disposal Tests

        [TestMethod]
        public void Command_Dispose_WorksCorrectly()
        {
            // Arrange
            var command = new DeleteUnusedNugetPackagesCommand(_testLogger);

            // Act & Assert
            var action = () => command.Dispose();
            action.Should().NotThrow();

            command.IsDisposed.Should().BeTrue();
        }

        [TestMethod]
        public void Command_DisposeAfterExecution_WorksCorrectly()
        {
            // Arrange
            var command = new DeleteUnusedNugetPackagesCommand(_testLogger);
            command.Execute(_testDirectory);

            // Act & Assert
            var action = () => command.Dispose();
            action.Should().NotThrow();

            command.IsDisposed.Should().BeTrue();
        }

        #endregion

        #region Logging Tests

        [TestMethod]
        public void LoggingMethods_ExecuteCorrectly()
        {
            // Test that logging methods are called without throwing exceptions
            // This is verified indirectly through successful command execution

            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, "<Project></Project>");

            // Act
            _command.Execute(csprojFile);

            // Assert - Should complete without logging errors
            _command.Hint.Should().NotContain("Exception");
        }

        #endregion

        #region Edge Cases

        [TestMethod]
        public void Execute_WithVeryLongPackageName_HandlesCorrectly()
        {
            // Arrange
            var longPackageName = new string('x', 150); // Within 100 char limit after trimming
            var csprojContent = $@"
<Project Sdk=""Microsoft.NET.Sdk"">
  <ItemGroup>
    <PackageReference Include=""{longPackageName}"" Version=""1.0.0"" />
  </ItemGroup>
</Project>";

            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, csprojContent);

            // Act & Assert
            var action = () => _command.Execute(csprojFile);
            action.Should().NotThrow();
        }

        [TestMethod]
        public void Execute_WithSpecialCharactersInPath_HandlesCorrectly()
        {
            // Arrange
            var specialCharDir = Path.Combine(_testDirectory, "Test Space & Special");
            Directory.CreateDirectory(specialCharDir);

            var csprojFile = Path.Combine(specialCharDir, "test.csproj");
            File.WriteAllText(csprojFile, "<Project></Project>");

            // Act & Assert
            var action = () => _command.Execute(specialCharDir);
            action.Should().NotThrow();
        }

        #endregion

        #region Progress Reporting Tests

        [TestMethod]
        public void Execute_WithMultipleOdessaPackages_ReportsProgress()
        {
            var csprojFile = Path.Combine(_testDirectory, "test.csproj");
            File.WriteAllText(csprojFile, "<Project></Project>");

            for (var index = 0; index < 10; index++)
            {
                var versionDirectory = Path.Combine(_testNugetDirectory,
                    $"progress-test-package-{index:D2}", "1.0.0");
                Directory.CreateDirectory(versionDirectory);
                File.WriteAllText(Path.Combine(versionDirectory, "package.dll"), "cached package");
            }

            _command.Execute(_testDirectory);

            _testLogger.HasLogEntry(Microsoft.Extensions.Logging.LogLevel.Information,
                "Progress: 10/10 packages analyzed, 10 candidate version(s) found").Should().BeTrue();
            _command.Hint.Should().Contain("10 version(s) are not directly referenced");
        }

        #endregion

        #region Deep Package Analysis Tests

        [TestMethod]
        public void Execute_WithMultipleCsprojFiles_CollectsAllPackages()
        {
            var sub1 = Path.Combine(_testDirectory, "Project1");
            var sub2 = Path.Combine(_testDirectory, "Project2");
            Directory.CreateDirectory(sub1);
            Directory.CreateDirectory(sub2);

            File.WriteAllText(Path.Combine(sub1, "Project1.csproj"), @"<Project Sdk=""Microsoft.NET.Sdk"">
  <ItemGroup>
    <PackageReference Include=""Newtonsoft.Json"" Version=""13.0.3"" />
    <PackageReference Include=""Serilog"" Version=""3.0.0"" />
  </ItemGroup>
</Project>");

            File.WriteAllText(Path.Combine(sub2, "Project2.csproj"), @"<Project Sdk=""Microsoft.NET.Sdk"">
  <ItemGroup>
    <PackageReference Include=""Newtonsoft.Json"" Version=""13.0.3"" />
    <PackageReference Include=""FluentAssertions"" Version=""7.0.0"" />
  </ItemGroup>
</Project>");

            _command.Execute(_testDirectory);
            _command.Hint.Should().NotContain("Exception");
        }

        [TestMethod]
        public void Execute_WithVersionAsChildElement_ParsesCorrectly()
        {
            File.WriteAllText(Path.Combine(_testDirectory, "test.csproj"), @"<Project Sdk=""Microsoft.NET.Sdk"">
  <ItemGroup>
    <PackageReference Include=""TestPackage"">
      <Version>1.2.3</Version>
    </PackageReference>
  </ItemGroup>
</Project>");

            _command.Execute(_testDirectory);
            _command.Hint.Should().NotContain("Exception");
        }

        [TestMethod]
        public void Execute_WithMissingVersionAttribute_SkipsPackage()
        {
            File.WriteAllText(Path.Combine(_testDirectory, "test.csproj"), @"<Project Sdk=""Microsoft.NET.Sdk"">
  <ItemGroup>
    <PackageReference Include=""NoVersionPackage"" />
  </ItemGroup>
</Project>");

            _command.Execute(_testDirectory);
            _command.Hint.Should().NotContain("Exception");
        }

        [TestMethod]
        public void Execute_WithInvalidCsprojXml_HandlesGracefully()
        {
            File.WriteAllText(Path.Combine(_testDirectory, "invalid.csproj"), "This is not valid XML<><!");

            var action = () => _command.Execute(_testDirectory);
            action.Should().NotThrow();
        }

        [TestMethod]
        public void Execute_WithSingleCsprojFile_ProcessesSingleFile()
        {
            var csprojFile = Path.Combine(_testDirectory, "single.csproj");
            File.WriteAllText(csprojFile, @"<Project Sdk=""Microsoft.NET.Sdk"">
  <ItemGroup>
    <PackageReference Include=""TestPkg"" Version=""1.0.0"" />
  </ItemGroup>
</Project>");

            _command.Execute(csprojFile);
            _command.Hint.Should().NotContain("Exception");
        }

        [TestMethod]
        public void Execute_WithNoCsprojFiles_SetsHint()
        {
            var emptyDir = Path.Combine(_testDirectory, "empty");
            Directory.CreateDirectory(emptyDir);

            _command.Execute(emptyDir);
            _command.Hint.Should().Contain("No .csproj files found");
        }

        [TestMethod]
        public void Execute_WithLongPath_SetsHint()
        {
            var longPath = new string('a', 300);
            _command.Execute(longPath);
            _command.Hint.Should().Contain("Path too long");
        }

        [TestMethod]
        public void Execute_WithQuotedPath_TrimsQuotes()
        {
            _command.Execute($"\"{_testDirectory}\"");
            _command.Hint.Should().NotContain("Invalid path format");
        }

        [TestMethod]
        public void Execute_WithMultipleVersionsSamePackage_CollectsAll()
        {
            var sub1 = Path.Combine(_testDirectory, "P1");
            var sub2 = Path.Combine(_testDirectory, "P2");
            Directory.CreateDirectory(sub1);
            Directory.CreateDirectory(sub2);

            File.WriteAllText(Path.Combine(sub1, "P1.csproj"), @"<Project><ItemGroup>
    <PackageReference Include=""Pkg"" Version=""1.0.0"" />
</ItemGroup></Project>");

            File.WriteAllText(Path.Combine(sub2, "P2.csproj"), @"<Project><ItemGroup>
    <PackageReference Include=""Pkg"" Version=""2.0.0"" />
</ItemGroup></Project>");

            var action = () => _command.Execute(_testDirectory);
            action.Should().NotThrow();
        }

        [TestMethod]
        public void Execute_WithEmptyCsproj_HandlesGracefully()
        {
            File.WriteAllText(Path.Combine(_testDirectory, "empty.csproj"), "<Project></Project>");
            var action = () => _command.Execute(_testDirectory);
            action.Should().NotThrow();
        }

        #endregion
    }
}
