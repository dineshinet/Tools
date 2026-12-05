using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.Tests.Infrastructure;

public sealed class ThrowOnInformationMessageLogger : ILogger
{
    private readonly TestLogger _inner;
    private readonly string _messageFragment;

    public ThrowOnInformationMessageLogger(TestLogger inner, string messageFragment)
    {
        _inner = inner;
        _messageFragment = messageFragment;
    }

    public IDisposable BeginScope<TState>(TState state) where TState : notnull => _inner.BeginScope(state);

    public bool IsEnabled(LogLevel logLevel) => _inner.IsEnabled(logLevel);

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var message = formatter(state, exception);
        if (logLevel == LogLevel.Information && message.Contains(_messageFragment, StringComparison.Ordinal))
            throw new UnauthorizedAccessException("Simulated access denied");

        _inner.Log(logLevel, eventId, state, exception, formatter);
    }
}
