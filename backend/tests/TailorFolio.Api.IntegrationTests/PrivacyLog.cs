using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace TailorFolio.Api.IntegrationTests;

/// <summary>Inspect in memory and retain only denial counts and a leak flag, even on failure.</summary>
internal sealed class PrivacyLog(string[] markers) : ILoggerProvider, ILogger
{
    private int exposed;
    private readonly ConcurrentDictionary<int, int> denials = new();
    public bool Exposed => Volatile.Read(ref exposed) != 0;
    public int Denials(int status) => denials.GetValueOrDefault(status);

    public ILogger CreateLogger(string categoryName) => this;
    public bool IsEnabled(LogLevel logLevel) => true;
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public void Dispose() { }

    private void Inspect(string? value)
    {
        if (value is not null && markers.Any(marker => value.Contains(marker, StringComparison.OrdinalIgnoreCase)))
            Interlocked.Exchange(ref exposed, 1);
    }

    public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Inspect(formatter(state, exception));
        Inspect(exception?.ToString());
        if (state is not IEnumerable<KeyValuePair<string, object?>> properties) return;
        foreach (var (key, value) in properties)
        {
            Inspect(value?.ToString());
            if (id.Name == "PrivateReadDenied" && key == "Status" && value is int status)
                denials.AddOrUpdate(status, 1, (_, count) => count + 1);
        }
    }
}
