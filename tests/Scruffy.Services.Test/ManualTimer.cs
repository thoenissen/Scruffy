using System;
using System.Threading;
using System.Threading.Tasks;

namespace Scruffy.Services.Test;

/// <summary>
/// One-time timer of the <see cref="ManualTimeProvider"/>
/// </summary>
internal sealed class ManualTimer : ITimer
{
    #region Fields

    /// <summary>
    /// Time provider
    /// </summary>
    private readonly ManualTimeProvider _timeProvider;

    /// <summary>
    /// Callback
    /// </summary>
    private readonly Action _callback;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="timeProvider">Time provider</param>
    /// <param name="callback">Callback</param>
    /// <param name="dueTime">Point in time at which the timer is due</param>
    public ManualTimer(ManualTimeProvider timeProvider, Action callback, DateTimeOffset dueTime)
    {
        _timeProvider = timeProvider;
        _callback = callback;
        DueTime = dueTime;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Point in time at which the timer is due
    /// </summary>
    public DateTimeOffset DueTime { get; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Fires the timer
    /// </summary>
    public void Fire()
    {
        _callback();
    }

    #endregion // Methods

    #region ITimer

    /// <inheritdoc/>
    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        throw new NotSupportedException();
    }

    #endregion // ITimer

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _timeProvider.Remove(this);
    }

    #endregion // IDisposable

    #region IAsyncDisposable

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        Dispose();

        return ValueTask.CompletedTask;
    }

    #endregion // IAsyncDisposable
}