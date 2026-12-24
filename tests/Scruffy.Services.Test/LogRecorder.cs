using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.Extensions.Logging;

namespace Scruffy.Services.Test;

/// <summary>
/// Logger which records all entries
/// </summary>
internal sealed class LogRecorder : ILogger
{
    #region Fields

    /// <summary>
    /// Recorded entries
    /// </summary>
    private readonly List<RecordedLogEntry> _entries = [];

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Count of recorded entries
    /// </summary>
    public int Count => _entries.Count;

    /// <summary>
    /// Exception which is thrown instead of recording an entry
    /// </summary>
    public Exception Failure { get; init; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Returns the only recorded entry
    /// </summary>
    /// <returns>Entry</returns>
    public RecordedLogEntry Single()
    {
        return _entries.Single();
    }

    #endregion // Methods

    #region ILogger

    /// <inheritdoc/>
    public IDisposable BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc/>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
    {
        if (Failure != null)
        {
            throw Failure;
        }

        var attributes = ((IEnumerable<KeyValuePair<string, object>>)state).ToDictionary(attribute => attribute.Key, attribute => attribute.Value);

        _entries.Add(new RecordedLogEntry(logLevel, formatter(state, exception), exception, attributes));
    }

    #endregion // ILogger
}