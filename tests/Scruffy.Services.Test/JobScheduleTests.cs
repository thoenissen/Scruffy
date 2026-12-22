using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.Core.JobScheduler;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="JobSchedule"/>
/// </summary>
/// <remarks>In 2026, daylight saving time in Germany starts on March 29 (02:00 to 03:00) and ends on October 25 (03:00 to 02:00).</remarks>
[TestClass]
public class JobScheduleTests
{
    #region Fields

    /// <summary>
    /// German time zone
    /// </summary>
    private static readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Time stamps are local times, a skipped time moves to the end of the gap, and an ambiguous one is its first occurrence
    /// </summary>
    /// <param name="timeStamp">Local time stamp</param>
    /// <param name="expected">Expected point in time</param>
    [TestMethod]
    [DataRow("2026-01-15T12:00:00", "2026-01-15T12:00:00+01:00")]
    [DataRow("2026-07-15T12:00:00", "2026-07-15T12:00:00+02:00")]
    [DataRow("2026-03-29T02:00:00", "2026-03-29T03:00:00+02:00")]
    [DataRow("2026-03-29T02:30:15", "2026-03-29T03:00:00+02:00")]
    [DataRow("2026-10-25T02:30:00", "2026-10-25T02:30:00+02:00")]
    [DataRow("2026-10-25T03:00:00", "2026-10-25T03:00:00+01:00")]
    public void GetSingleRunConvertsLocalTime(string timeStamp, string expected)
    {
        var localTime = Parse(timeStamp).DateTime;

        Assert.AreEqual(Parse(expected), JobSchedule.GetSingleRun(localTime, _timeZone));
        Assert.AreEqual(Parse(expected), JobSchedule.GetSingleRun(DateTime.SpecifyKind(localTime, DateTimeKind.Local), _timeZone));
    }

    /// <summary>
    /// UTC time stamps are not converted
    /// </summary>
    [TestMethod]
    public void GetSingleRunKeepsUtc()
    {
        Assert.AreEqual(Parse("2026-07-15T12:00:00Z"), JobSchedule.GetSingleRun(new DateTime(2026, 7, 15, 12, 0, 0, DateTimeKind.Utc), _timeZone));
    }

    /// <summary>
    /// The limits of <see cref="DateTime"/> are valid time stamps
    /// </summary>
    [TestMethod]
    public void GetSingleRunSupportsLimits()
    {
        Assert.AreEqual(DateTimeOffset.MinValue, JobSchedule.GetSingleRun(DateTime.MinValue, _timeZone));
        Assert.IsGreaterThan(Parse("9999-12-31T00:00:00Z"), JobSchedule.GetSingleRun(DateTime.MaxValue, _timeZone));
    }

    /// <summary>
    /// A daily job is due once per day, also across both daylight saving changes
    /// </summary>
    /// <param name="after">Previous run or current time</param>
    /// <param name="timeOfDay">Time of day</param>
    /// <param name="expected">Expected run</param>
    [TestMethod]
    [DataRow("2026-01-15T01:59:59+01:00", "02:00", "2026-01-15T02:00:00+01:00")]
    [DataRow("2026-01-15T02:00:00+01:00", "02:00", "2026-01-16T02:00:00+01:00")]
    [DataRow("2026-01-15T00:00:00+01:00", "00:00", "2026-01-16T00:00:00+01:00")]
    [DataRow("2026-03-28T02:00:00+01:00", "02:00", "2026-03-29T03:00:00+02:00")]
    [DataRow("2026-03-29T03:00:00+02:00", "02:00", "2026-03-30T02:00:00+02:00")]
    [DataRow("2026-03-29T00:00:00+01:00", "00:00", "2026-03-30T00:00:00+02:00")]
    [DataRow("2026-10-24T02:00:00+02:00", "02:00", "2026-10-25T02:00:00+02:00")]
    [DataRow("2026-10-25T02:00:00+02:00", "02:00", "2026-10-26T02:00:00+01:00")]
    [DataRow("2026-10-25T02:10:00+01:00", "02:30", "2026-10-26T02:30:00+01:00")]
    [DataRow("2026-10-25T00:00:00+02:00", "00:00", "2026-10-26T00:00:00+01:00")]
    public void GetNextDailyRun(string after, string timeOfDay, string expected)
    {
        Assert.AreEqual(Parse(expected), JobSchedule.GetNextDailyRun(Parse(after), ParseTime(timeOfDay), _timeZone));
    }

    /// <summary>
    /// A weekly job is due once per week, also across both daylight saving changes
    /// </summary>
    /// <param name="after">Previous run or current time</param>
    /// <param name="dayOfWeek">Day of the week</param>
    /// <param name="timeOfDay">Time of day</param>
    /// <param name="expected">Expected run</param>
    [TestMethod]
    [DataRow("2026-01-14T21:00:00+01:00", DayOfWeek.Wednesday, "20:00", "2026-01-21T20:00:00+01:00")]
    [DataRow("2026-01-14T19:00:00+01:00", DayOfWeek.Wednesday, "20:00", "2026-01-14T20:00:00+01:00")]
    [DataRow("2026-01-14T21:00:00+01:00", DayOfWeek.Tuesday, "20:00", "2026-01-20T20:00:00+01:00")]
    [DataRow("2026-01-14T00:30:00+01:00", DayOfWeek.Wednesday, "00:15", "2026-01-21T00:15:00+01:00")]
    [DataRow("2026-03-25T20:00:00+01:00", DayOfWeek.Wednesday, "20:00", "2026-04-01T20:00:00+02:00")]
    [DataRow("2026-03-22T02:30:00+01:00", DayOfWeek.Sunday, "02:30", "2026-03-29T03:00:00+02:00")]
    [DataRow("2026-03-29T03:00:00+02:00", DayOfWeek.Sunday, "02:30", "2026-04-05T02:30:00+02:00")]
    [DataRow("2026-10-21T20:00:00+02:00", DayOfWeek.Wednesday, "20:00", "2026-10-28T20:00:00+01:00")]
    [DataRow("2026-10-18T02:30:00+02:00", DayOfWeek.Sunday, "02:30", "2026-10-25T02:30:00+02:00")]
    [DataRow("2026-10-25T02:30:00+02:00", DayOfWeek.Sunday, "02:30", "2026-11-01T02:30:00+01:00")]
    public void GetNextWeeklyRun(string after, DayOfWeek dayOfWeek, string timeOfDay, string expected)
    {
        Assert.AreEqual(Parse(expected), JobSchedule.GetNextWeeklyRun(Parse(after), dayOfWeek, ParseTime(timeOfDay), _timeZone));
    }

    /// <summary>
    /// An interval job keeps its rhythm and skips the runs it has missed
    /// </summary>
    /// <param name="secondsSincePreviousRun">Seconds since the previous run was due</param>
    /// <param name="expectedSeconds">Expected seconds between the previous and the next run</param>
    [TestMethod]
    [DataRow(-5, 20)]
    [DataRow(0, 20)]
    [DataRow(5, 20)]
    [DataRow(19, 20)]
    [DataRow(30, 40)]
    [DataRow(70, 80)]
    public void GetNextIntervalRun(int secondsSincePreviousRun, int expectedSeconds)
    {
        var previousRun = Parse("2026-01-15T12:00:00Z");

        Assert.AreEqual(previousRun.AddSeconds(expectedSeconds),
                        JobSchedule.GetNextIntervalRun(previousRun, previousRun.AddSeconds(secondsSincePreviousRun), TimeSpan.FromSeconds(20)));
    }

    /// <summary>
    /// Parses a point in time
    /// </summary>
    /// <param name="value">Value</param>
    /// <returns>Point in time</returns>
    private static DateTimeOffset Parse(string value)
    {
        return DateTimeOffset.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Parses a time of day
    /// </summary>
    /// <param name="value">Value</param>
    /// <returns>Time of day</returns>
    private static TimeSpan ParseTime(string value)
    {
        return TimeSpan.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    #endregion // Methods
}