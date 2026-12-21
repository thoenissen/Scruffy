namespace Scruffy.Services.Core.JobScheduler;

/// <summary>
/// Calculation of the times at which jobs are due
/// </summary>
/// <remarks>A local time skipped by a daylight saving change is due at the first valid moment after the gap, an ambiguous one at its first occurrence</remarks>
public static class JobSchedule
{
    #region Methods

    /// <summary>
    /// Get the point in time of a job which runs once
    /// </summary>
    /// <param name="timeStamp">Time stamp, a local time unless it is marked as UTC</param>
    /// <param name="timeZone">Local time zone</param>
    /// <returns>Point in time</returns>
    public static DateTimeOffset GetSingleRun(DateTime timeStamp, TimeZoneInfo timeZone)
    {
        if (timeStamp.Kind == DateTimeKind.Utc)
        {
            return new DateTimeOffset(timeStamp);
        }

        var localTime = DateTime.SpecifyKind(timeStamp, DateTimeKind.Unspecified);

        if (timeZone.IsInvalidTime(localTime))
        {
            localTime = localTime.AddTicks(-(localTime.Ticks % TimeSpan.TicksPerMinute));

            while (timeZone.IsInvalidTime(localTime))
            {
                localTime = localTime.AddMinutes(1);
            }
        }

        // The first occurrence of an ambiguous time is the one with the larger offset
        var offset = timeZone.IsAmbiguousTime(localTime)
                         ? timeZone.GetAmbiguousTimeOffsets(localTime).Max()
                         : timeZone.GetUtcOffset(localTime);

        // Clamped, because default(DateTime) is a valid time in the past
        var utcTicks = Math.Clamp(localTime.Ticks - offset.Ticks, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks);

        return new DateTimeOffset(utcTicks, TimeSpan.Zero);
    }

    /// <summary>
    /// Get the next run of a daily job
    /// </summary>
    /// <param name="after">The run is later than this point in time</param>
    /// <param name="timeOfDay">Local time of day</param>
    /// <param name="timeZone">Local time zone</param>
    /// <returns>Point in time</returns>
    public static DateTimeOffset GetNextDailyRun(DateTimeOffset after, TimeSpan timeOfDay, TimeZoneInfo timeZone)
    {
        var date = TimeZoneInfo.ConvertTime(after, timeZone).Date;
        var nextRun = GetSingleRun(date.Add(timeOfDay), timeZone);

        while (nextRun <= after)
        {
            date = date.AddDays(1);
            nextRun = GetSingleRun(date.Add(timeOfDay), timeZone);
        }

        return nextRun;
    }

    /// <summary>
    /// Get the next run of a weekly job
    /// </summary>
    /// <param name="after">The run is later than this point in time</param>
    /// <param name="dayOfWeek">Local day of the week</param>
    /// <param name="timeOfDay">Local time of day</param>
    /// <param name="timeZone">Local time zone</param>
    /// <returns>Point in time</returns>
    public static DateTimeOffset GetNextWeeklyRun(DateTimeOffset after, DayOfWeek dayOfWeek, TimeSpan timeOfDay, TimeZoneInfo timeZone)
    {
        var date = TimeZoneInfo.ConvertTime(after, timeZone).Date;

        date = date.AddDays(((int)dayOfWeek - (int)date.DayOfWeek + 7) % 7);

        var nextRun = GetSingleRun(date.Add(timeOfDay), timeZone);

        return nextRun > after
                   ? nextRun
                   : GetSingleRun(date.AddDays(7).Add(timeOfDay), timeZone);
    }

    /// <summary>
    /// Get the next run of a job which runs in a fixed interval
    /// </summary>
    /// <param name="previousRun">Point in time at which the previous run was due</param>
    /// <param name="now">Current time; runs which were due until then are skipped</param>
    /// <param name="interval">Interval</param>
    /// <returns>Point in time</returns>
    public static DateTimeOffset GetNextIntervalRun(DateTimeOffset previousRun, DateTimeOffset now, TimeSpan interval)
    {
        var skippedRuns = now > previousRun
                              ? (now - previousRun).Ticks / interval.Ticks
                              : 0;

        return previousRun.AddTicks((skippedRuns + 1) * interval.Ticks);
    }

    #endregion // Methods
}