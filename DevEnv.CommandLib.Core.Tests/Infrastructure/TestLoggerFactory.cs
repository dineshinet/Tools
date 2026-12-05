using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Tests.Infrastructure
{
    /// <summary>
    /// Factory for creating test loggers and logger configurations.
    /// </summary>
    public static class TestLoggerFactory
    {
        /// <summary>
        /// Creates a test logger with console output.
        /// </summary>
        public static ILogger CreateConsoleLogger(string categoryName = "Test")
        {
            var factory = LoggerFactory.Create(builder =>
            {
                builder
                    .SetMinimumLevel(LogLevel.Trace)
                    .AddConsole()
                    .AddDebug();
            });

            return factory.CreateLogger(categoryName);
        }

        /// <summary>
        /// Creates a test logger factory with custom configuration.
        /// </summary>
        public static ILoggerFactory CreateTestLoggerFactory(LogLevel minimumLevel = LogLevel.Information)
        {
            return LoggerFactory.Create(builder =>
            {
                builder
                    .SetMinimumLevel(minimumLevel)
                    .AddSimpleConsole(options =>
                    {
                        options.IncludeScopes = true;
                        options.TimestampFormat = "HH:mm:ss.fff ";
                    })
                    .AddDebug();
            });
        }

        /// <summary>
        /// Creates a silent logger that doesn't output anything (for performance tests).
        /// </summary>
        public static ILogger CreateSilentLogger(string categoryName = "Test")
        {
            var factory = LoggerFactory.Create(builder =>
            {
                // No providers added - silent logger
            });

            return factory.CreateLogger(categoryName);
        }

        /// <summary>
        /// Creates a memory logger that captures all log entries.
        /// </summary>
        public static (ILogger logger, TestLogger testLogger) CreateMemoryLogger(string categoryName = "Test")
        {
            var testLogger = new TestLogger();
            var factory = LoggerFactory.Create(builder =>
            {
                builder.AddProvider(new SingleLoggerProvider(categoryName, testLogger));
            });

            return (factory.CreateLogger(categoryName), testLogger);
        }

        /// <summary>
        /// Creates a logger for unit tests with DEBUG output.
        /// </summary>
        /// <param name="categoryName">Category name for the logger.</param>
        /// <returns>A configured logger instance.</returns>
        public static ILogger CreateLogger(string categoryName = "Test")
        {
            using var loggerFactory = LoggerFactory.Create(builder =>
                builder
                    .SetMinimumLevel(LogLevel.Debug)
                    .AddSimpleConsole(options =>
                    {
                        options.IncludeScopes = false;
                        options.TimestampFormat = "HH:mm:ss ";
                    })
                    .AddDebug());

            return loggerFactory.CreateLogger(categoryName);
        }

        /// <summary>
        /// Creates a logger for performance tests with INFO level logging.
        /// </summary>
        /// <param name="categoryName">Category name for the logger.</param>
        /// <returns>A configured logger instance.</returns>
        public static ILogger CreatePerformanceLogger(string categoryName = "Performance")
        {
            using var loggerFactory = LoggerFactory.Create(builder =>
                builder
                    .SetMinimumLevel(LogLevel.Information)
                    .AddSimpleConsole(options =>
                    {
                        options.IncludeScopes = false;
                        options.TimestampFormat = "HH:mm:ss ";
                    })
                    .AddDebug());

            return loggerFactory.CreateLogger(categoryName);
        }
    }

    /// <summary>
    /// Logger provider that returns a single pre-configured logger.
    /// </summary>
    internal class SingleLoggerProvider : ILoggerProvider
    {
        private readonly string _categoryName;
        private readonly TestLogger _logger;

        public SingleLoggerProvider(string categoryName, TestLogger logger)
        {
            _categoryName = categoryName;
            _logger = logger;
        }

        public ILogger CreateLogger(string categoryName)
        {
            return categoryName == _categoryName ? _logger : new TestLogger();
        }

        public void Dispose()
        {
            // Nothing to dispose
        }
    }
}