using System;

using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Scruffy.Services.Test;

/// <summary>
/// Passes every log record to a callback
/// </summary>
internal sealed class CallbackLogProcessor : BaseProcessor<LogRecord>
{
    #region Fields

    /// <summary>
    /// Callback
    /// </summary>
    private readonly Action<LogRecord> _callback;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="callback">Callback</param>
    public CallbackLogProcessor(Action<LogRecord> callback)
    {
        _callback = callback;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Count of processed records
    /// </summary>
    public int Count { get; private set; }

    #endregion // Properties

    #region BaseProcessor

    /// <inheritdoc/>
    public override void OnEnd(LogRecord data)
    {
        Count++;

        _callback(data);
    }

    #endregion // BaseProcessor
}