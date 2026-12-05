using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Tests.Infrastructure
{
    /// <summary>
    /// In-memory logger for capturing log messages during tests.
    /// </summary>
    public class TestLogger : ILogger
    {
        private readonly List<LogEntry> _logEntries = new();
        private readonly Lock _lock = new();

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => new TestScope();

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (_lock)
            {
                _logEntries.Add(new LogEntry
                {
                    LogLevel = logLevel,
                    EventId = eventId,
                    Message = formatter(state, exception),
                    Exception = exception,
                    Timestamp = DateTimeOffset.UtcNow
                });
            }
        }

        public IReadOnlyList<LogEntry> GetLogEntries()
        {
            lock (_lock)
            {
                return _logEntries.ToList();
            }
        }

        public IReadOnlyList<LogEntry> GetLogEntries(LogLevel level)
        {
            lock (_lock)
            {
                return _logEntries.Where(e => e.LogLevel == level).ToList();
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _logEntries.Clear();
            }
        }

        public bool HasLogEntry(LogLevel level, string messageContains)
        {
            lock (_lock)
            {
                return _logEntries.Any(e => e.LogLevel == level && e.Message.Contains(messageContains, StringComparison.OrdinalIgnoreCase));
            }
        }

        private class TestScope : IDisposable
        {
            public void Dispose() { }
        }
    }

    /// <summary>
    /// Represents a log entry captured by TestLogger.
    /// </summary>
    public class LogEntry
    {
        public LogLevel LogLevel { get; init; }
        public EventId EventId { get; init; }
        public string Message { get; init; } = string.Empty;
        public Exception? Exception { get; init; }
        public DateTimeOffset Timestamp { get; init; }
    }

    /// <summary>
    /// Test logger provider for creating TestLogger instances.
    /// </summary>
    public class TestLoggerProvider : ILoggerProvider
    {
        private readonly Dictionary<string, TestLogger> _loggers = new();
        private readonly Lock _lock = new();

        public ILogger CreateLogger(string categoryName)
        {
            lock (_lock)
            {
                if (!_loggers.TryGetValue(categoryName, out var logger))
                {
                    logger = new TestLogger();
                    _loggers[categoryName] = logger;
                }
                return logger;
            }
        }

        public TestLogger GetLogger(string categoryName)
        {
            lock (_lock)
            {
                return _loggers.TryGetValue(categoryName, out var logger) ? logger : new TestLogger();
            }
        }

        public IReadOnlyDictionary<string, TestLogger> GetAllLoggers()
        {
            lock (_lock)
            {
                return new Dictionary<string, TestLogger>(_loggers);
            }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                _loggers.Clear();
            }
        }
    }
}