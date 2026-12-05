using DevEnv.CommandLib.Core;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Tests.Infrastructure
{
    /// <summary>
    /// Base class for all test classes, providing common test infrastructure and utilities.
    /// </summary>
    [TestClass]
    public abstract class TestBase
    {
        protected ILoggerFactory LoggerFactory { get; private set; } = null!;
        protected ILogger Logger { get; private set; } = null!;
        public TestContext TestContext { get; set; } = null!;

        [TestInitialize]
        public virtual void TestInitialize()
        {
            // Create a logger factory for tests
            LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(builder =>
            {
                builder
                    .SetMinimumLevel(LogLevel.Trace)
                    .AddConsole();
            });

            Logger = LoggerFactory.CreateLogger(GetType());
            Logger.LogInformation($"Starting test: {TestContext?.TestName}");
        }

        [TestCleanup]
        public virtual void TestCleanup()
        {
            Logger?.LogInformation($"Completed test: {TestContext?.TestName}");
            LoggerFactory?.Dispose();
        }

        /// <summary>
        /// Creates a temporary directory for testing and ensures it's cleaned up.
        /// </summary>
        protected string CreateTemporaryDirectory()
        {
            var tempPath = Path.Combine(Path.GetTempPath(), $"DevEnvToolsTest_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempPath);
            return tempPath;
        }

        /// <summary>
        /// Safely deletes a directory and all its contents, ignoring any errors.
        /// </summary>
        protected void SafeDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch (Exception ex)
            {
                Logger?.LogWarning($"Failed to delete test directory {path}: {ex.Message}");
            }
        }

        /// <summary>
        /// Creates a test command string context from a command string.
        /// </summary>
        protected CommandStringContext CreateCommandContext(string commandString)
        {
            return new CommandStringContext(commandString);
        }

        /// <summary>
        /// Waits for an async operation with a timeout and asserts completion.
        /// </summary>
        protected async Task WaitForCompletionAsync(Func<Task> operation, TimeSpan? timeout = null)
        {
            timeout ??= TimeSpan.FromSeconds(30);

            using var cts = new CancellationTokenSource(timeout.Value);
            var task = operation();

            var completedTask = await Task.WhenAny(task, Task.Delay(timeout.Value, cts.Token));

            if (completedTask != task)
            {
                Assert.Fail($"Operation timed out after {timeout.Value.TotalSeconds} seconds");
            }

            await task; // Await to get any exceptions
        }
    }
}
