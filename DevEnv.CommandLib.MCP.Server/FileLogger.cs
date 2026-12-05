using System.Collections.Concurrent;
using System.Security;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.MCP.Server;

/// <summary>
/// Provider for file-based logging with synchronized logger creation and disposal.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly string _filePath;
    private readonly ConcurrentDictionary<string, FileLogger> _loggers = new();
    private readonly object _sync = new();
    private bool _disposed;

    public FileLoggerProvider(string filePath)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
    }

    public ILogger CreateLogger(string categoryName)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _loggers.GetOrAdd(categoryName, name => new FileLogger(_filePath, name));
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;

            _disposed = true;
            _loggers.Clear();
        }
    }
}

/// <summary>
/// File-based logger with a process-wide lock shared by categories writing to the same file.
/// </summary>
public sealed class FileLogger : ILogger
{
    private static readonly ConcurrentDictionary<string, object> FileLocks = new(
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    private readonly string _filePath;
    private readonly string _categoryName;
    private readonly object _fileLock;

    public FileLogger(string filePath, string categoryName)
    {
        _filePath = Path.GetFullPath(filePath ?? throw new ArgumentNullException(nameof(filePath)));
        _categoryName = categoryName ?? throw new ArgumentNullException(nameof(categoryName));
        _fileLock = FileLocks.GetOrAdd(_filePath, _ => new object());
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;

        ArgumentNullException.ThrowIfNull(formatter);

        var message = formatter(state, exception);
        var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
        var logEntry = $"[{timestamp}] [{logLevel}] [{_categoryName}] {message}";

        if (exception != null)
        {
            logEntry += $"{Environment.NewLine}Exception: {exception}";
        }

        lock (_fileLock)
        {
            try
            {
                File.AppendAllText(_filePath, logEntry + Environment.NewLine);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                Console.Error.WriteLine($"Failed to write MCP log file '{_filePath}': {ex}");
            }
        }
    }
}
