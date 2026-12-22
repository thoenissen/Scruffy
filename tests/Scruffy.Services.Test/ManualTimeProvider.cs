using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Scruffy.Services.Test;

/// <summary>
/// Time provider whose clock only moves when a test moves it
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    #region Fields

    /// <summary>
    /// Lock
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Pending timers
    /// </summary>
    private readonly List<ManualTimer> _timers = [];

    /// <summary>
    /// Created timers which no test has waited for yet
    /// </summary>
    private readonly Channel<ManualTimer> _createdTimers = Channel.CreateUnbounded<ManualTimer>();

    /// <summary>
    /// Local time zone
    /// </summary>
    private readonly TimeZoneInfo _localTimeZone;

    /// <summary>
    /// Current time
    /// </summary>
    private DateTimeOffset _now;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="now">Current time</param>
    /// <param name="localTimeZone">Local time zone</param>
    public ManualTimeProvider(DateTimeOffset now, TimeZoneInfo localTimeZone)
    {
        _now = now;
        _localTimeZone = localTimeZone;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Number of pending timers
    /// </summary>
    public int PendingTimers
    {
        get
        {
            lock (_lock)
            {
                return _timers.Count;
            }
        }
    }

    /// <summary>
    /// Points in time at which the pending timers are due, in ascending order
    /// </summary>
    public List<DateTimeOffset> DueTimes
    {
        get
        {
            lock (_lock)
            {
                return _timers.Select(timer => timer.DueTime).Order().ToList();
            }
        }
    }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Waits until one more timer has been created
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task WaitForTimerAsync()
    {
        return _createdTimers.Reader
                             .ReadAsync()
                             .AsTask()
                             .WaitAsync(TimeSpan.FromSeconds(30));
    }

    /// <summary>
    /// Moves the clock and fires the timers which are due by then
    /// </summary>
    /// <param name="now">New current time</param>
    public void MoveTo(DateTimeOffset now)
    {
        Fire(now, timer => timer.DueTime <= now);
    }

    /// <summary>
    /// Moves the clock and fires all pending timers, even if they are not due yet
    /// </summary>
    /// <param name="now">New current time</param>
    public void MoveToAndFireEarly(DateTimeOffset now)
    {
        Fire(now, _ => true);
    }

    /// <summary>
    /// Removes a timer
    /// </summary>
    /// <param name="timer">Timer</param>
    public void Remove(ManualTimer timer)
    {
        lock (_lock)
        {
            _timers.Remove(timer);
        }
    }

    /// <summary>
    /// Moves the clock and fires timers on the thread pool, like real ones
    /// </summary>
    /// <param name="now">New current time</param>
    /// <param name="predicate">Selects the timers</param>
    private void Fire(DateTimeOffset now, Func<ManualTimer, bool> predicate)
    {
        List<ManualTimer> timers;

        lock (_lock)
        {
            _now = now;

            timers = _timers.Where(predicate).ToList();

            _timers.RemoveAll(timers.Contains);
        }

        foreach (var timer in timers)
        {
            ThreadPool.QueueUserWorkItem(_ => timer.Fire());
        }
    }

    #endregion // Methods

    #region TimeProvider

    /// <inheritdoc/>
    public override TimeZoneInfo LocalTimeZone => _localTimeZone;

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
        {
            return _now;
        }
    }

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
    {
        // Limit of the real timers
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dueTime.TotalMilliseconds, uint.MaxValue - 1);

        ManualTimer timer;

        lock (_lock)
        {
            timer = new ManualTimer(this, () => callback(state), _now + dueTime);

            _timers.Add(timer);
        }

        _createdTimers.Writer.TryWrite(timer);

        return timer;
    }

    #endregion // TimeProvider
}