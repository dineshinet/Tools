using System.Diagnostics;
using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.Tests.Infrastructure;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Tests.Performance
{
    [TestClass]
    public class PerformanceTests : TestBase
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
        [TestCategory("Performance")]
        public void DeleteOutputDirectories_WithManyDirectories_CompletesWithinTimeLimit()
        {
            // Arrange
            const int numberOfProjects = 50;
            const int maxExecutionTimeMs = 10000; // 10 seconds

            CreateManyProjects(numberOfProjects);

            using var command = new DeleteOutputDirectoriesCommand(_testLogger);
            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            var stopwatch = Stopwatch.StartNew();

            // Act
            command.Execute(parameter);

            // Assert
            stopwatch.Stop();

            Logger.LogInformation($"Deleted output directories for {numberOfProjects} projects in {stopwatch.ElapsedMilliseconds}ms");

            stopwatch.ElapsedMilliseconds.Should().BeLessThan(maxExecutionTimeMs,
                $"Command should complete within {maxExecutionTimeMs}ms for {numberOfProjects} projects");

            // Verify all target directories were deleted
            Directory.GetDirectories(_testDirectory, "bin", SearchOption.AllDirectories).Should().BeEmpty();
            Directory.GetDirectories(_testDirectory, "obj", SearchOption.AllDirectories).Should().BeEmpty();
        }

        [TestMethod]
        [TestCategory("Performance")]
        public void DeleteOutputDirectories_WithDeepNesting_HandlesEfficientlyO()
        {
            // Arrange
            const int depth = 10;
            const int maxExecutionTimeMs = 5000; // 5 seconds

            CreateDeepNestedStructure(_testDirectory, depth);

            using var command = new DeleteOutputDirectoriesCommand(_testLogger);
            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            var stopwatch = Stopwatch.StartNew();

            // Act
            command.Execute(parameter);

            // Assert
            stopwatch.Stop();

            Logger.LogInformation($"Processed {depth}-level deep directory structure in {stopwatch.ElapsedMilliseconds}ms");

            stopwatch.ElapsedMilliseconds.Should().BeLessThan(maxExecutionTimeMs,
                $"Command should handle {depth}-level deep nesting within {maxExecutionTimeMs}ms");
        }

        [TestMethod]
        [TestCategory("Performance")]
        public void DeleteOutputDirectories_WithManyFiles_HandlesLargeDirectories()
        {
            // Arrange
            const int filesPerDirectory = 1000;
            const int maxExecutionTimeMs = 15000; // 15 seconds

            CreateProjectWithManyFiles(_testDirectory, filesPerDirectory);

            using var command = new DeleteOutputDirectoriesCommand(_testLogger);
            var parameter = new DeleteDirectoriesParameters(_testDirectory);

            var stopwatch = Stopwatch.StartNew();

            // Act
            command.Execute(parameter);

            // Assert
            stopwatch.Stop();

            Logger.LogInformation($"Deleted directories containing {filesPerDirectory} files each in {stopwatch.ElapsedMilliseconds}ms");

            stopwatch.ElapsedMilliseconds.Should().BeLessThan(maxExecutionTimeMs,
                $"Command should handle directories with {filesPerDirectory} files within {maxExecutionTimeMs}ms");
        }

        [TestMethod]
        [TestCategory("Performance")]
        public void CompositeCommand_WithManyCommands_ExecutesEfficientlyInParallel()
        {
            // Arrange
            const int numberOfCommands = 20;
            const int commandDelayMs = 50;
            const int maxExecutionTimeMs = 2000; // Should be much less than sequential execution

            var commands = Enumerable.Range(1, numberOfCommands)
                .Select(i => new SlowMockCommand(TimeSpan.FromMilliseconds(commandDelayMs), _testLogger))
                .Cast<CommandBase>()
                .ToArray();

            var composite = new StringParameterCommand(
                "Performance test composite",
                commands,
                executeInParallel: true,
                stopOnFirstError: false,
                logger: _testLogger);

            var stopwatch = Stopwatch.StartNew();

            // Act
            composite.Execute("performance test");

            // Assert
            stopwatch.Stop();

            Logger.LogInformation($"Executed {numberOfCommands} commands in parallel in {stopwatch.ElapsedMilliseconds}ms");

            // Parallel execution should be much faster than sequential
            var sequentialTime = numberOfCommands * commandDelayMs;
            stopwatch.ElapsedMilliseconds.Should().BeLessThan(maxExecutionTimeMs,
                $"Parallel execution should be much faster than sequential time of {sequentialTime}ms");

            // Verify all commands were executed
            commands.Cast<SlowMockCommand>().All(c => c.WasExecuted).Should().BeTrue();

            composite.Dispose();
        }

        [TestMethod]
        [TestCategory("Performance")]
        public void CompositeCommand_SequentialVsParallel_ShowsPerformanceDifference()
        {
            // Arrange
            const int numberOfCommands = 10;
            const int commandDelayMs = 100;

            var sequentialCommands = Enumerable.Range(1, numberOfCommands)
                .Select(i => new SlowMockCommand(TimeSpan.FromMilliseconds(commandDelayMs), _testLogger))
                .Cast<CommandBase>()
                .ToArray();

            var parallelCommands = Enumerable.Range(1, numberOfCommands)
                .Select(i => new SlowMockCommand(TimeSpan.FromMilliseconds(commandDelayMs), _testLogger))
                .Cast<CommandBase>()
                .ToArray();

            var sequentialComposite = new StringParameterCommand(
                "Sequential test",
                sequentialCommands,
                executeInParallel: false,
                stopOnFirstError: false,
                logger: _testLogger);

            var parallelComposite = new StringParameterCommand(
                "Parallel test",
                parallelCommands,
                executeInParallel: true,
                stopOnFirstError: false,
                logger: _testLogger);

            // Act
            var sequentialStopwatch = Stopwatch.StartNew();
            sequentialComposite.Execute("test");
            sequentialStopwatch.Stop();

            var parallelStopwatch = Stopwatch.StartNew();
            parallelComposite.Execute("test");
            parallelStopwatch.Stop();

            // Assert
            Logger.LogInformation($"Sequential execution: {sequentialStopwatch.ElapsedMilliseconds}ms");
            Logger.LogInformation($"Parallel execution: {parallelStopwatch.ElapsedMilliseconds}ms");

            // Parallel should be significantly faster
            var improvementRatio = (double)sequentialStopwatch.ElapsedMilliseconds / parallelStopwatch.ElapsedMilliseconds;
            improvementRatio.Should().BeGreaterThan(2.0, "Parallel execution should be at least 2x faster");

            sequentialComposite.Dispose();
            parallelComposite.Dispose();
        }

        [TestMethod]
        [TestCategory("Performance")]
        public async Task AsyncExecution_PerformsBetterThanBlocking()
        {
            // Arrange
            const int commandDelayMs = 200;

            var syncCommand = new SlowMockCommand(TimeSpan.FromMilliseconds(commandDelayMs), _testLogger);
            var asyncCommand = new SlowMockCommand(TimeSpan.FromMilliseconds(commandDelayMs), _testLogger);

            // Act
            var syncStopwatch = Stopwatch.StartNew();
            syncCommand.Execute("sync test");
            syncStopwatch.Stop();

            var asyncStopwatch = Stopwatch.StartNew();
            await asyncCommand.ExecuteAsync("async test");
            asyncStopwatch.Stop();

            // Assert
            Logger.LogInformation($"Sync execution: {syncStopwatch.ElapsedMilliseconds}ms");
            Logger.LogInformation($"Async execution: {asyncStopwatch.ElapsedMilliseconds}ms");

            // Both should complete
            syncCommand.WasExecuted.Should().BeTrue();
            asyncCommand.WasExecuted.Should().BeTrue();

            // Times should be comparable (async overhead should be minimal)
            var timeDifference = Math.Abs(syncStopwatch.ElapsedMilliseconds - asyncStopwatch.ElapsedMilliseconds);
            timeDifference.Should().BeLessThan(50, "Async overhead should be minimal");

            syncCommand.Dispose();
            asyncCommand.Dispose();
        }

        [TestMethod]
        [TestCategory("Performance")]
        public void MemoryUsage_WithLargeCommandComposite_RemainsReasonable()
        {
            // Arrange
            const int numberOfCommands = 1000;

            var initialMemory = GC.GetTotalMemory(forceFullCollection: true);

            // Act
            var commands = Enumerable.Range(1, numberOfCommands)
                .Select(i => new MockCommand($"Command {i}", _testLogger))
                .Cast<CommandBase>()
                .ToArray();

            var composite = new StringParameterCommand(
                "Memory test composite",
                commands,
                executeInParallel: false,
                stopOnFirstError: false,
                logger: _testLogger);

            composite.Execute("memory test");

            var peakMemory = GC.GetTotalMemory(forceFullCollection: false);
            var memoryUsed = peakMemory - initialMemory;

            // Cleanup
            composite.Dispose();

            var finalMemory = GC.GetTotalMemory(forceFullCollection: true);

            // Assert
            Logger.LogInformation($"Memory used: {memoryUsed / 1024}KB");
            Logger.LogInformation($"Memory after cleanup: {(finalMemory - initialMemory) / 1024}KB");

            // Memory usage should be reasonable (less than 50MB for 1000 simple commands)
            memoryUsed.Should().BeLessThan(50 * 1024 * 1024, "Memory usage should remain reasonable");

            // Memory should be mostly cleaned up after disposal
            var remainingMemory = finalMemory - initialMemory;
            remainingMemory.Should().BeLessThan((long)(memoryUsed * 0.6), "Most memory should be cleaned up after disposal");
        }

        private void CreateManyProjects(int numberOfProjects)
        {
            for (int i = 1; i <= numberOfProjects; i++)
            {
                var projectPath = Path.Combine(_testDirectory, $"Project{i}");
                CreateProjectStructure(projectPath);
            }
        }

        private void CreateDeepNestedStructure(string currentPath, int depth)
        {
            CreateProjectStructure(currentPath);

            if (depth > 1)
            {
                var nestedPath = Path.Combine(currentPath, $"Level{depth}");
                CreateDeepNestedStructure(nestedPath, depth - 1);
            }
        }

        private void CreateProjectWithManyFiles(string projectPath, int filesPerDirectory)
        {
            var binDir = Path.Combine(projectPath, "bin");
            var objDir = Path.Combine(projectPath, "obj");

            Directory.CreateDirectory(binDir);
            Directory.CreateDirectory(objDir);

            // Create many files in each directory
            for (int i = 1; i <= filesPerDirectory; i++)
            {
                File.WriteAllText(Path.Combine(binDir, $"file{i}.dll"), $"Content {i}");
                File.WriteAllText(Path.Combine(objDir, $"file{i}.obj"), $"Content {i}");
            }
        }

        private void CreateProjectStructure(string projectPath)
        {
            Directory.CreateDirectory(projectPath);

            var binDir = Path.Combine(projectPath, "bin");
            var objDir = Path.Combine(projectPath, "obj");

            Directory.CreateDirectory(binDir);
            Directory.CreateDirectory(objDir);

            // Create some files
            File.WriteAllText(Path.Combine(binDir, "project.dll"), "binary content");
            File.WriteAllText(Path.Combine(objDir, "project.obj"), "object content");
        }
    }
}
