using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.Tests.Infrastructure;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Tests.Integration
{
    [TestClass]
    public class CommandExecutionIntegrationTests : TestBase
    {
        private string _testDirectory = null!;
        private TestLogger _testLogger = null!;

        [TestInitialize]
        public override void TestInitialize()
        {
            base.TestInitialize();
            _testLogger = new TestLogger();
            _testDirectory = CreateTemporaryDirectory();
        }

        [TestCleanup]
        public override void TestCleanup()
        {
            SafeDeleteDirectory(_testDirectory);
            base.TestCleanup();
        }

        [TestMethod]
        public void RealWorldScenario_CleanupMultipleProjects_ExecutesSuccessfully()
        {
            // Arrange - Create a realistic project structure
            var project1 = Path.Combine(_testDirectory, "Project1");
            var project2 = Path.Combine(_testDirectory, "Project2");
            var project3 = Path.Combine(_testDirectory, "Project3");

            CreateProjectStructure(project1);
            CreateProjectStructure(project2);
            CreateProjectStructure(project3);

            // Verify initial structure exists
            Directory.GetDirectories(_testDirectory, "bin", SearchOption.AllDirectories).Should().HaveCount(3);
            Directory.GetDirectories(_testDirectory, "obj", SearchOption.AllDirectories).Should().HaveCount(3);

            // Act
            using var command = new DeleteOutputDirectoriesCommand(_testLogger);
            var parameter = new DeleteDirectoriesParameters(_testDirectory);
            command.Execute(parameter);

            // Assert
            Directory.GetDirectories(_testDirectory, "bin", SearchOption.AllDirectories).Should().BeEmpty();
            Directory.GetDirectories(_testDirectory, "obj", SearchOption.AllDirectories).Should().BeEmpty();

            // Verify project directories still exist
            Directory.Exists(project1).Should().BeTrue();
            Directory.Exists(project2).Should().BeTrue();
            Directory.Exists(project3).Should().BeTrue();
        }

        [TestMethod]
        public void RealWorldScenario_CompositeCommandWithCleanup_ExecutesInSequence()
        {
            // Arrange
            CreateProjectStructure(_testDirectory);

            var cleanupCommand = new DeleteOutputDirectoriesCommand(_testLogger);
            var mockCommand1 = new MockCommand("Before cleanup", _testLogger);
            var mockCommand2 = new MockCommand("After cleanup", _testLogger);

            var compositeBuilder = new CommandQueueBuilder("Integration test composite", _testLogger);
            compositeBuilder
                .EnqueueCommand(mockCommand1)
                .EnqueueCommand(cleanupCommand)
                .EnqueueCommand(mockCommand2);

            using var composite = compositeBuilder.Build();

            // Act
            composite.Execute(_testDirectory);

            // Assert
            mockCommand1.WasExecuted.Should().BeTrue();
            mockCommand2.WasExecuted.Should().BeTrue();

            // Verify cleanup worked
            Directory.GetDirectories(_testDirectory, "bin", SearchOption.AllDirectories).Should().BeEmpty();
            Directory.GetDirectories(_testDirectory, "obj", SearchOption.AllDirectories).Should().BeEmpty();
        }

        [TestMethod]
        public async Task RealWorldScenario_AsyncCommandExecution_HandlesLongRunningOperations()
        {
            // Arrange
            CreateLargeProjectStructure(_testDirectory);

            using var command = new DeleteOutputDirectoriesCommand(_testLogger);
            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            // Act
            await command.ExecuteAsync(parameter);

            // Assert
            stopwatch.Stop();

            // Verify cleanup completed
            Directory.GetDirectories(_testDirectory, "bin", SearchOption.AllDirectories).Should().BeEmpty();
            Directory.GetDirectories(_testDirectory, "obj", SearchOption.AllDirectories).Should().BeEmpty();

            // Log execution time for performance monitoring
            Logger.LogInformation($"Async cleanup completed in {stopwatch.ElapsedMilliseconds}ms");
            stopwatch.ElapsedMilliseconds.Should().BeLessThan(30000); // Should complete within 30 seconds
        }

        [TestMethod]
        public void RealWorldScenario_ParallelCommandExecution_ExecutesCommandsInParallel()
        {
            // Arrange
            var slowCommand1 = new SlowMockCommand(TimeSpan.FromMilliseconds(100), _testLogger);
            var slowCommand2 = new SlowMockCommand(TimeSpan.FromMilliseconds(100), _testLogger);
            var slowCommand3 = new SlowMockCommand(TimeSpan.FromMilliseconds(100), _testLogger);

            var composite = new StringParameterCommand(
                "Parallel test",
                new CommandBase[] { slowCommand1, slowCommand2, slowCommand3 },
                executeInParallel: true,
                stopOnFirstError: false,
                logger: _testLogger);

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            // Act
            composite.Execute("test");

            // Assert
            stopwatch.Stop();

            slowCommand1.WasExecuted.Should().BeTrue();
            slowCommand2.WasExecuted.Should().BeTrue();
            slowCommand3.WasExecuted.Should().BeTrue();

            // Parallel execution should be faster than sequential
            stopwatch.ElapsedMilliseconds.Should().BeLessThan(250); // Much less than 300ms (3 × 100ms)

            composite.Dispose();
        }

        [TestMethod]
        public void RealWorldScenario_ErrorHandlingInCompositeCommand_RecoversGracefully()
        {
            // Arrange
            CreateProjectStructure(_testDirectory);

            var successCommand1 = new MockCommand("Success 1", _testLogger);
            var failingCommand = new FailingMockCommand("Simulated failure", _testLogger);
            var successCommand2 = new MockCommand("Success 2", _testLogger);
            var cleanupCommand = new DeleteOutputDirectoriesCommand(_testLogger);

            var composite = new StringParameterCommand(
                "Error handling test",
                new CommandBase[] { successCommand1, failingCommand, successCommand2, cleanupCommand },
                executeInParallel: false,
                stopOnFirstError: false, // Continue on error
                logger: _testLogger);

            // Act
            composite.Execute(_testDirectory);

            // Assert
            successCommand1.WasExecuted.Should().BeTrue();
            failingCommand.WasExecuted.Should().BeTrue();
            successCommand2.WasExecuted.Should().BeTrue();

            // Cleanup should still run despite the failure
            Directory.GetDirectories(_testDirectory, "bin", SearchOption.AllDirectories).Should().BeEmpty();

            // Verify error was logged
            _testLogger.HasLogEntry(Microsoft.Extensions.Logging.LogLevel.Warning, "commands failed").Should().BeTrue();

            composite.Dispose();
        }

        [TestMethod]
        public void RealWorldScenario_CommandStringParsing_HandlesComplexParameters()
        {
            // Arrange
            CreateProjectStructure(_testDirectory);
            var excludeDir = Path.Combine(_testDirectory, "Important");
            Directory.CreateDirectory(excludeDir);
            var excludeBin = Path.Combine(excludeDir, "bin");
            Directory.CreateDirectory(excludeBin);

            using var command = new DeleteOutputDirectoriesCommand(_testLogger);
            var commandString = $"cleanup | {_testDirectory} | {excludeDir}";
            var context = CreateCommandContext(commandString);

            // Act - Use System.Windows.Input.ICommand interface for CommandStringContext
            ((System.Windows.Input.ICommand)command).Execute(context);

            // Assert
            // Regular bin directories should be deleted
            Directory.GetDirectories(_testDirectory, "bin", SearchOption.AllDirectories)
                .Where(d => !d.StartsWith(excludeDir))
                .Should().BeEmpty();

            // Excluded bin directory should remain
            Directory.Exists(excludeBin).Should().BeTrue();
        }

        [TestMethod]
        public void RealWorldScenario_LargeDirectoryStructure_PerformsEfficiently()
        {
            // Arrange
            CreateDeepProjectStructure(_testDirectory, depth: 5, branchingFactor: 3);

            using var command = new DeleteOutputDirectoriesCommand(_testLogger);
            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            // Act
            command.Execute(parameter);

            // Assert
            stopwatch.Stop();

            Directory.GetDirectories(_testDirectory, "bin", SearchOption.AllDirectories).Should().BeEmpty();
            Directory.GetDirectories(_testDirectory, "obj", SearchOption.AllDirectories).Should().BeEmpty();

            Logger.LogInformation($"Deep structure cleanup completed in {stopwatch.ElapsedMilliseconds}ms");
            stopwatch.ElapsedMilliseconds.Should().BeLessThan(10000); // Should complete within 10 seconds
        }

        //[TestMethod]
        //public void RealWorldScenario_EvalTodosCommand_WithNoTodoAttributes_SucceedsGracefully()
        //{
        //    // Arrange
        //    var assemblyDirectory = CreateTemporaryDirectory();
        //    CreateTestAssemblyWithoutTodos(assemblyDirectory, "TestAssembly.dll");

        //    using var command = new EvalTodosCommand(_testLogger);

        //    // Act
        //    Action act = () => command.Execute(assemblyDirectory);

        //    // Assert
        //    act.Should().NotThrow();
        //    command.Hint.Should().Contain("No TODO attributes found");

        //    SafeDeleteDirectory(assemblyDirectory);
        //}

        //[TestMethod]
        //public void RealWorldScenario_EvalTodosCommand_WithInvalidDirectory_FailsGracefully()
        //{
        //    // Arrange
        //    using var command = new EvalTodosCommand(_testLogger);
        //    var nonExistentPath = "C:\\NonExistentDirectory";

        //    // Act & Assert
        //    Action act = () => command.Execute(nonExistentPath);
        //    act.Should().NotThrow(); // The command should handle invalid paths gracefully
        //    command.Hint.Should().Contain("Parameter should be a built/output Path");
        //}

        //[TestMethod]
        //public void RealWorldScenario_EvalTodosCommand_WithDirectoryWithoutDlls_FailsGracefully()
        //{
        //    // Arrange
        //    var emptyDirectory = CreateTemporaryDirectory();
        //    using var command = new EvalTodosCommand(_testLogger);

        //    // Act & Assert
        //    Action act = () => command.Execute(emptyDirectory);
        //    act.Should().NotThrow(); // The command should handle directories without DLLs gracefully
        //    command.Hint.Should().Contain("Assemblies not found in the path");

        //    SafeDeleteDirectory(emptyDirectory);
        //}

        //[TestMethod]
        //public void RealWorldScenario_EvalTodosCommand_UsingCommandStringContext_ParsesParametersCorrectly()
        //{
        //    // Arrange
        //    var assemblyDirectory = CreateTemporaryDirectory();
        //    CreateTestAssemblyWithoutTodos(assemblyDirectory, "TestAssembly.dll");

        //    using var command = new EvalTodosCommand(_testLogger);
        //    var commandString = $"EvalTodos | {assemblyDirectory}";
        //    var context = CreateCommandContext(commandString);

        //    // Act
        //    Action act = () => ((System.Windows.Input.ICommand)command).Execute(context);

        //    // Assert
        //    act.Should().NotThrow();
        //    command.Hint.Should().Contain("No TODO attributes found");

        //    SafeDeleteDirectory(assemblyDirectory);
        //}

        //[TestMethod]
        //public void RealWorldScenario_EvalTodosCommand_WithMalformedAssemblies_HandlesErrorsGracefully()
        //{
        //    // Arrange
        //    var assemblyDirectory = CreateTemporaryDirectory();
        //    CreateMalformedAssembly(assemblyDirectory, "BadAssembly.dll");
        //    CreateTestAssemblyWithoutTodos(assemblyDirectory, "GoodAssembly.dll");

        //    using var command = new EvalTodosCommand(_testLogger);

        //    // Act
        //    Action act = () => command.Execute(assemblyDirectory);

        //    // Assert
        //    act.Should().NotThrow("Command should handle malformed assemblies gracefully");
        //    // Command should complete even with some bad assemblies
        //    command.Hint.Should().NotBeEmpty();

        //    SafeDeleteDirectory(assemblyDirectory);
        //}

        private void CreateProjectStructure(string projectPath)
        {
            Directory.CreateDirectory(projectPath);

            var binDir = Path.Combine(projectPath, "bin");
            var objDir = Path.Combine(projectPath, "obj");
            var srcDir = Path.Combine(projectPath, "src");

            Directory.CreateDirectory(binDir);
            Directory.CreateDirectory(objDir);
            Directory.CreateDirectory(srcDir);

            // Create some files
            File.WriteAllText(Path.Combine(binDir, "project.dll"), "binary content");
            File.WriteAllText(Path.Combine(objDir, "project.obj"), "object content");
            File.WriteAllText(Path.Combine(srcDir, "Program.cs"), "source content");
        }

        private void CreateLargeProjectStructure(string rootPath)
        {
            for (int i = 1; i <= 20; i++)
            {
                var projectPath = Path.Combine(rootPath, $"Project{i}");
                CreateProjectStructure(projectPath);

                // Add nested structure
                var nestedPath = Path.Combine(projectPath, $"Nested{i}");
                CreateProjectStructure(nestedPath);
            }
        }

        private void CreateDeepProjectStructure(string currentPath, int depth, int branchingFactor)
        {
            if (depth <= 0) return;

            CreateProjectStructure(currentPath);

            for (int i = 1; i <= branchingFactor; i++)
            {
                var childPath = Path.Combine(currentPath, $"Level{depth}_Branch{i}");
                CreateDeepProjectStructure(childPath, depth - 1, branchingFactor);
            }
        }

        private void CreateTestAssemblyWithoutTodos(string directory, string fileName)
        {
            var filePath = Path.Combine(directory, fileName);
            // Create a minimal valid PE header for testing
            var peHeader = new byte[]
            {
                0x4D, 0x5A, // MZ signature
                0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x00,
                0xB8, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x80, 0x00,
                0x00, 0x00, 0x0E, 0x1F, 0xBA, 0x0E, 0x00, 0xB4, 0x09, 0xCD, 0x21, 0xB8, 0x01, 0x4C,
                0xCD, 0x21, 0x54, 0x68, 0x69, 0x73, 0x20, 0x70, 0x72, 0x6F, 0x67, 0x72, 0x61, 0x6D,
                0x20, 0x63, 0x61, 0x6E, 0x6E, 0x6F, 0x74, 0x20, 0x62, 0x65, 0x20, 0x72, 0x75, 0x6E,
                0x20, 0x69, 0x6E, 0x20, 0x44, 0x4F, 0x53, 0x20, 0x6D, 0x6F, 0x64, 0x65, 0x2E, 0x0D,
                0x0D, 0x0A, 0x24, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
            };
            File.WriteAllBytes(filePath, peHeader);
        }

        private void CreateMalformedAssembly(string directory, string fileName)
        {
            var filePath = Path.Combine(directory, fileName);
            // Create a file that looks like a DLL but isn't valid
            File.WriteAllBytes(filePath, new byte[] { 0x4D, 0x5A, 0xFF, 0xFF }); // Invalid PE header
        }
    }
}
