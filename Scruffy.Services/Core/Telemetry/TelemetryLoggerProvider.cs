using Microsoft.Extensions.Logging;

namespace Scruffy.Services.Core.Telemetry;

/// <summary>
/// Forwards the log entries of a host to the telemetry. The telemetry outlives the host, so this provider does not own the factory.
/// </summary>
[ProviderAlias("OpenTelemetry")]
internal sealed class TelemetryLoggerProvider : ILoggerProvider
{
    #region Fields

    /// <summary>
    /// Logger factory of the telemetry
    /// </summary>
    private readonly ILoggerFactory _loggerFactory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="loggerFactory">Logger factory of the telemetry</param>
    public TelemetryLoggerProvider(ILoggerFactory loggerFactory)
    {
        _loggerFactory = loggerFactory;
    }

    #endregion // Constructor

    #region ILoggerProvider

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName)
    {
        return _loggerFactory.CreateLogger(categoryName);
    }

    #endregion // ILoggerProvider

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        // The factory belongs to the telemetry
    }

    #endregion // IDisposable
}