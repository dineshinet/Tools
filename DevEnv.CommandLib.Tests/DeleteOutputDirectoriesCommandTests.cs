using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.Tests.Infrastructure;

namespace DevEnv.CommandLib.Tests
{
    [TestClass]
    public class DeleteOutputDirectoriesCommandTests : TestBase
    {
        private DeleteOutputDirectoriesCommand _command = null!;
        private string _testDirectory = null!;
        private TestLogger _testLogger = null!;

        [TestInitialize]
        public override void TestInitialize()
        {
            base.TestInitialize();
            _testLogger = new TestLogger();
            _command = new DeleteOutputDirectoriesCommand(_testLogger);
            _testDirectory = CreateTemporaryDirectory();
        }

        [TestCleanup]
        public override void TestCleanup()
        {
            _command?.Dispose();
            SafeDeleteDirectory(_testDirectory);
            base.TestCleanup();
        }

        [TestMethod]
        public void Constructor_InitializesCorrectly()
        {
            // Act & Assert
            _command.Should().NotBeNull();
            _command.Hint.Should().Contain("deletes program output directories");
        }

        [TestMethod]
        public void Execute_WithValidDirectory_DeletesTargetDirectories()
        {
            // Arrange
            var binDir = Path.Combine(_testDirectory, "bin");
            var objDir = Path.Combine(_testDirectory, "obj");
            var testResultsDir = Path.Combine(_testDirectory, "TestResults");

            Directory.CreateDirectory(binDir);
            Directory.CreateDirectory(objDir);
            Directory.CreateDirectory(testResultsDir);

            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            // Act
            _command.Execute(parameter);

            // Assert
            Directory.Exists(binDir).Should().BeFalse();
            Directory.Exists(objDir).Should().BeFalse();
            Directory.Exists(testResultsDir).Should().BeFalse();
            _command.Hint.Should().Contain("Cleanup completed");
        }

        [TestMethod]
        public void Execute_WithNestedDirectories_DeletesRecursively()
        {
            // Arrange
            var projectDir = Path.Combine(_testDirectory, "Project1");
            var subProjectDir = Path.Combine(projectDir, "SubProject");
            var binDir = Path.Combine(subProjectDir, "bin");
            var objDir = Path.Combine(projectDir, "obj");

            Directory.CreateDirectory(binDir);
            Directory.CreateDirectory(objDir);

            // Create some files in the directories
            File.WriteAllText(Path.Combine(binDir, "test.dll"), "test content");
            File.WriteAllText(Path.Combine(objDir, "test.obj"), "test content");

            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            // Act
            _command.Execute(parameter);

            // Assert
            Directory.Exists(binDir).Should().BeFalse();
            Directory.Exists(objDir).Should().BeFalse();
            Directory.Exists(projectDir).Should().BeTrue(); // Parent should remain
            Directory.Exists(subProjectDir).Should().BeTrue(); // Parent should remain
        }

        [TestMethod]
        public void Execute_WithExcludePaths_SkipsExcludedDirectories()
        {
            // Arrange
            var binDir1 = Path.Combine(_testDirectory, "Project1", "bin");
            var binDir2 = Path.Combine(_testDirectory, "Project2", "bin");

            Directory.CreateDirectory(binDir1);
            Directory.CreateDirectory(binDir2);

            var excludePath = Path.Combine(_testDirectory, "Project1");
            var parameter = new DeleteDirectoriesParameters(_testDirectory, new[] { excludePath });

            // Act
            _command.Execute(parameter);

            // Assert
            Directory.Exists(binDir1).Should().BeTrue(); // Should be excluded
            Directory.Exists(binDir2).Should().BeFalse(); // Should be deleted
        }

        [TestMethod]
        public void Execute_WithReadOnlyFiles_SuccessfullyDeletes()
        {
            // Arrange
            var binDir = Path.Combine(_testDirectory, "bin");
            Directory.CreateDirectory(binDir);

            var readOnlyFile = Path.Combine(binDir, "readonly.dll");
            File.WriteAllText(readOnlyFile, "test content");
            File.SetAttributes(readOnlyFile, FileAttributes.ReadOnly);

            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            // Act
            _command.Execute(parameter);

            // Assert
            Directory.Exists(binDir).Should().BeFalse();
            File.Exists(readOnlyFile).Should().BeFalse();
        }

        [TestMethod]
        public void CanExecute_WithValidDirectory_ReturnsTrue()
        {
            // Arrange
            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            // Act
            var result = ((ICommand<DeleteDirectoriesParameters>)_command).CanExecute(parameter);

            // Assert
            result.Should().BeTrue();
        }

        [TestMethod]
        public void CanExecute_WithNullParameter_ReturnsFalse()
        {
            // Act
            var result = ((ICommand<DeleteDirectoriesParameters>)_command).CanExecute(null!);

            // Assert
            result.Should().BeFalse();
            _command.Hint.Should().Contain("Parameter cannot be null");
        }

        [TestMethod]
        public void CanExecute_WithNonExistentDirectory_ReturnsFalse()
        {
            // Arrange
            var nonExistentPath = Path.Combine(_testDirectory, "NonExistent");
            var parameter = new DeleteDirectoriesParameters(nonExistentPath);

            // Act
            var result = ((ICommand<DeleteDirectoriesParameters>)_command).CanExecute(parameter);

            // Assert
            result.Should().BeFalse();
            _command.Hint.Should().Contain("Directory does not exist");
        }

        [TestMethod]
        public void CanExecute_WithEmptyRootPath_ReturnsFalse()
        {
            // Arrange
            var parameter = new DeleteDirectoriesParameters("");

            // Act
            var result = ((ICommand<DeleteDirectoriesParameters>)_command).CanExecute(parameter);

            // Assert
            result.Should().BeFalse();
            _command.Hint.Should().Contain("Root path cannot be null or empty");
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithCommandContext_ParsesCorrectly()
        {
            // Arrange
            var context = CreateCommandContext($"cleanup | {_testDirectory}");

            // Act - Use the System.Windows.Input.ICommand interface to execute with CommandStringContext
            ((System.Windows.Input.ICommand)_command).Execute(context);

            // Assert
            _command.Hint.Should().Contain("Cleanup completed");
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithCommandContextAndExcludes_ParsesCorrectly()
        {
            // Arrange
            var excludePath = Path.Combine(_testDirectory, "exclude");
            Directory.CreateDirectory(excludePath);

            var context = CreateCommandContext($"cleanup | {_testDirectory} | {excludePath}");

            // Act - Use the System.Windows.Input.ICommand interface to execute with CommandStringContext
            ((System.Windows.Input.ICommand)_command).Execute(context);

            // Assert
            _command.Hint.Should().Contain("Cleanup completed");
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithoutParameters_UsesCurrentDirectory()
        {
            // Arrange
            var context = CreateCommandContext("cleanup");
            var originalDirectory = Environment.CurrentDirectory;

            try
            {
                // Change to test directory
                Environment.CurrentDirectory = _testDirectory;

                // Act & Assert - Should not throw
                var action = () => ((System.Windows.Input.ICommand)_command).Execute(context);
                action.Should().NotThrow();
                _testLogger.HasLogEntry(Microsoft.Extensions.Logging.LogLevel.Warning, "No path supplied").Should().BeTrue();
            }
            finally
            {
                Environment.CurrentDirectory = originalDirectory;
            }
        }

        [TestMethod]
        public void Execute_WithInvalidExcludePath_ThrowsDirectoryNotFoundException()
        {
            // Arrange
            var invalidExcludePath = Path.Combine(_testDirectory, "NonExistentExclude");
            var context = CreateCommandContext($"cleanup | {_testDirectory} | {invalidExcludePath}");

            // Act & Assert
            var action = () => ((System.Windows.Input.ICommand)_command).Execute(context);
            action.Should().Throw<DirectoryNotFoundException>()
                .WithMessage("*Exclude path(s) do not exist*");
        }

        [TestMethod]
        public void Execute_WithInvalidExcludePath_DoesNotDeleteTargetDirectories()
        {
            var binDir = Path.Combine(_testDirectory, "bin");
            var invalidExcludePath = Path.Combine(_testDirectory, "NonExistentExclude");
            Directory.CreateDirectory(binDir);

            var action = () => _command.Execute(new DeleteDirectoriesParameters(_testDirectory, [invalidExcludePath]));

            action.Should().Throw<DirectoryNotFoundException>();
            Directory.Exists(binDir).Should().BeTrue();
        }

        [TestMethod]
        public void Execute_WithHiddenDirectories_SkipsHiddenDirectories()
        {
            // Arrange
            var hiddenDir = Path.Combine(_testDirectory, ".hidden");
            var binInHidden = Path.Combine(hiddenDir, "bin");

            Directory.CreateDirectory(binInHidden);

            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            // Act
            _command.Execute(parameter);

            // Assert
            Directory.Exists(binInHidden).Should().BeTrue(); // Hidden directory should be skipped
        }

        [TestMethod]
        public async Task ExecuteAsync_WithValidDirectory_DeletesDirectoriesAsynchronously()
        {
            // Arrange
            var binDir = Path.Combine(_testDirectory, "bin");
            var objDir = Path.Combine(_testDirectory, "obj");

            Directory.CreateDirectory(binDir);
            Directory.CreateDirectory(objDir);

            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            // Act
            await _command.ExecuteAsync(parameter);

            // Assert
            Directory.Exists(binDir).Should().BeFalse();
            Directory.Exists(objDir).Should().BeFalse();
        }

        [TestMethod]
        public void Execute_WithMultipleTargetDirectories_DeletesAllTargetTypes()
        {
            // Arrange
            var binDir = Path.Combine(_testDirectory, "bin");
            var objDir = Path.Combine(_testDirectory, "obj");
            var domainAssembliesDir = Path.Combine(_testDirectory, "DomainAssemblies");
            var testResultsDir = Path.Combine(_testDirectory, "TestResults");

            Directory.CreateDirectory(binDir);
            Directory.CreateDirectory(objDir);
            Directory.CreateDirectory(domainAssembliesDir);
            Directory.CreateDirectory(testResultsDir);

            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            // Act
            _command.Execute(parameter);

            // Assert
            Directory.Exists(binDir).Should().BeFalse();
            Directory.Exists(objDir).Should().BeFalse();
            Directory.Exists(domainAssembliesDir).Should().BeFalse();
            Directory.Exists(testResultsDir).Should().BeFalse();
        }

        [TestMethod]
        public void Execute_TracksDeletedAndSkippedCounts()
        {
            // Arrange
            var binDir = Path.Combine(_testDirectory, "bin");
            var objDir = Path.Combine(_testDirectory, "obj");
            var regularDir = Path.Combine(_testDirectory, "src"); // Should be skipped

            Directory.CreateDirectory(binDir);
            Directory.CreateDirectory(objDir);
            Directory.CreateDirectory(regularDir);

            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            // Act
            _command.Execute(parameter);

            // Assert
            _command.Hint.Should().Contain("Deleted: 2 directories");
            Directory.Exists(regularDir).Should().BeTrue(); // Regular directory should remain
        }

        [TestMethod]
        public void CanCoreExecute_WithNullParameter_ReturnsFalse()
        {
            var result = ((ICommand<DeleteDirectoriesParameters>)_command).CanExecute(null!);
            result.Should().BeFalse();
            _command.Hint.Should().Contain("Parameter cannot be null");
        }

        [TestMethod]
        public void CanCoreExecute_WithEmptyPath_ReturnsFalse()
        {
            var param = new DeleteDirectoriesParameters(" ");
            var result = ((ICommand<DeleteDirectoriesParameters>)_command).CanExecute(param);
            result.Should().BeFalse();
            _command.Hint.Should().Contain("Root path cannot be null or empty");
        }

        [TestMethod]
        public void CanCoreExecute_WithNonExistentDirectory_ReturnsFalse()
        {
            var param = new DeleteDirectoriesParameters(Path.Combine(_testDirectory, "nope"));
            var result = ((ICommand<DeleteDirectoriesParameters>)_command).CanExecute(param);
            result.Should().BeFalse();
            _command.Hint.Should().Contain("Directory does not exist");
        }

        [TestMethod]
        public void Execute_WithNullParameter_ThrowsNullReferenceException()
        {
            var action = () => _command.Execute(null!);
            action.Should().Throw<NullReferenceException>();
            _command.Hint.Should().Contain("Exception in ExecuteAsync");
        }

        [TestMethod]
        public void Execute_WithNestedBinDirectories_DeletesAll()
        {
            var subProject = Path.Combine(_testDirectory, "SubProject");
            var subBin = Path.Combine(subProject, "bin");
            var subObj = Path.Combine(subProject, "obj");

            Directory.CreateDirectory(subBin);
            Directory.CreateDirectory(subObj);
            File.WriteAllText(Path.Combine(subBin, "test.dll"), "binary");

            var parameter = new DeleteDirectoriesParameters(_testDirectory);
            _command.Execute(parameter);

            Directory.Exists(subBin).Should().BeFalse();
            Directory.Exists(subObj).Should().BeFalse();
        }

        [TestMethod]
        public void Execute_WithExcludePaths_SkipsExcluded()
        {
            var binDir = Path.Combine(_testDirectory, "bin");
            var subDir = Path.Combine(_testDirectory, "KeepProject");
            var subBin = Path.Combine(subDir, "bin");

            Directory.CreateDirectory(binDir);
            Directory.CreateDirectory(subBin);

            var parameter = new DeleteDirectoriesParameters(_testDirectory, [subDir]);
            _command.Execute(parameter);

            Directory.Exists(binDir).Should().BeFalse();
            Directory.Exists(subBin).Should().BeTrue();
        }

        [TestMethod]
        public void Execute_WithReadOnlyFiles_RemovesAttributesAndDeletes()
        {
            var binDir = Path.Combine(_testDirectory, "bin");
            Directory.CreateDirectory(binDir);

            var readOnlyFile = Path.Combine(binDir, "readonly.dll");
            File.WriteAllText(readOnlyFile, "test");
            File.SetAttributes(readOnlyFile, FileAttributes.ReadOnly);

            var parameter = new DeleteDirectoriesParameters(_testDirectory);
            _command.Execute(parameter);

            Directory.Exists(binDir).Should().BeFalse();
        }

        [TestMethod]
        public void Execute_WithEmptyDirectory_CompletesWithZeroDeleted()
        {
            var parameter = new DeleteDirectoriesParameters(_testDirectory);
            _command.Execute(parameter);
            _command.Hint.Should().Contain("Deleted: 0 directories");
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithMultipleParams_SetsExcludePaths()
        {
            var excludeDir = Path.Combine(_testDirectory, "exclude");
            Directory.CreateDirectory(excludeDir);

            var context = CreateCommandContext($"cleanup | {_testDirectory} | {excludeDir}");
            ((System.Windows.Input.ICommand)_command).Execute(context);
            // Should parse without errors
        }

        [TestMethod]
        public void InitializeAndGetParameter_WithNullContext_UsesCurrentDirectoryAndLogsWarning()
        {
            var parameter = _command.InitializeAndGetParameter(null);

            parameter.RootPath.Should().Be(Environment.CurrentDirectory);
            _testLogger.HasLogEntry(Microsoft.Extensions.Logging.LogLevel.Warning, "No path supplied").Should().BeTrue();
        }

        [TestMethod]
        public void DeleteDirectoriesParameters_DefaultExcludePaths_IsNull()
        {
            var param = new DeleteDirectoriesParameters("/some/path");
            param.ExcludePaths.Should().BeNull();
        }

        [TestMethod]
        public void DeleteDirectoriesParameters_WithExcludePaths_SetsArray()
        {
            var excludes = new[] { "/path1", "/path2" };
            var param = new DeleteDirectoriesParameters("/some/path", excludes);
            param.ExcludePaths.Should().BeEquivalentTo(excludes);
        }

        [TestMethod]
        public void Execute_WithDomainAssembliesDirectory_DeletesIt()
        {
            var domainDir = Path.Combine(_testDirectory, "DomainAssemblies");
            Directory.CreateDirectory(domainDir);
            File.WriteAllText(Path.Combine(domainDir, "assembly.dll"), "content");

            var parameter = new DeleteDirectoriesParameters(_testDirectory);
            _command.Execute(parameter);

            Directory.Exists(domainDir).Should().BeFalse();
            _command.Hint.Should().Contain("Deleted: 1 directories");
        }

        [TestMethod]
        public void Execute_WithNonTargetDirectories_DoesNotDeleteThem()
        {
            var srcDir = Path.Combine(_testDirectory, "src");
            var configDir = Path.Combine(_testDirectory, "config");
            Directory.CreateDirectory(srcDir);
            Directory.CreateDirectory(configDir);

            var parameter = new DeleteDirectoriesParameters(_testDirectory);
            _command.Execute(parameter);

            Directory.Exists(srcDir).Should().BeTrue();
            Directory.Exists(configDir).Should().BeTrue();
            _command.Hint.Should().Contain("Deleted: 0 directories");
        }

        [TestMethod]
        public void Execute_WithDeeplyNestedTargetDirectories_DeletesAllTargets()
        {
            var deep = Path.Combine(_testDirectory, "L1", "L2", "L3", "bin");
            Directory.CreateDirectory(deep);
            File.WriteAllText(Path.Combine(deep, "app.exe"), "binary");

            var parameter = new DeleteDirectoriesParameters(_testDirectory);
            _command.Execute(parameter);

            Directory.Exists(deep).Should().BeFalse();
        }

        [TestMethod]
        public void Constructor_WithoutLogger_InitializesCorrectly()
        {
            using var cmd = new DeleteOutputDirectoriesCommand();
            cmd.Should().NotBeNull();
            cmd.Hint.Should().Contain("deletes program output directories");
        }
    }
}
