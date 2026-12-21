using System;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Data.Enumerations.Calendar;
using Scruffy.Data.Services.Calendar;
using Scruffy.Services.Calendar;

namespace Scruffy.Services.Test.Calendar;

/// <summary>
/// Tests for <see cref="WeekDayOfMonthSchedule"/>
/// </summary>
[TestClass]
public class WeekDayOfMonthScheduleTests
{
    #region Methods

    /// <summary>
    /// Without an occurrence, there is an appointment in every week of the next four months
    /// </summary>
    [TestMethod]
    public void GetTimeStampsReturnsEveryWeek()
    {
        var timeStamps = GetTimeStamps(new WeekDayOfMonthData
                                       {
                                           DayOfWeek = DayOfWeek.Monday
                                       });

        Assert.HasCount(17, timeStamps);
        Assert.AreEqual("2026-01-05 20:30", timeStamps[0]);
        Assert.AreEqual("2026-01-12 20:30", timeStamps[1]);
        Assert.AreEqual("2026-04-27 20:30", timeStamps[^1]);
    }

    /// <summary>
    /// With an occurrence, there is one appointment per month
    /// </summary>
    [TestMethod]
    public void GetTimeStampsReturnsOccurrenceOfEveryMonth()
    {
        var timeStamps = GetTimeStamps(new WeekDayOfMonthData
                                       {
                                           DayOfWeek = DayOfWeek.Thursday,
                                           OccurenceCount = 1
                                       });

        Assert.AreSequenceEqual(["2026-01-01 20:30", "2026-02-05 20:30", "2026-03-05 20:30", "2026-04-02 20:30"], timeStamps);
    }

    /// <summary>
    /// Months without the occurrence are skipped
    /// </summary>
    [TestMethod]
    public void GetTimeStampsSkipsMonthsWithoutOccurrence()
    {
        var timeStamps = GetTimeStamps(new WeekDayOfMonthData
                                       {
                                           DayOfWeek = DayOfWeek.Thursday,
                                           OccurenceCount = 5
                                       });

        Assert.AreSequenceEqual(["2026-01-29 20:30", "2026-04-30 20:30"], timeStamps);
    }

    /// <summary>
    /// The options limit the months
    /// </summary>
    /// <param name="options">Options</param>
    /// <param name="optionsData">Data of the options</param>
    /// <param name="expected">Expected months</param>
    [TestMethod]
    [DataRow(WeekDayOfMonthSpecialOptions.EvenMonth, null, "02,04")]
    [DataRow(WeekDayOfMonthSpecialOptions.UnevenMonth, null, "01,03")]
    [DataRow(WeekDayOfMonthSpecialOptions.MonthSelection, "[2,3]", "02,03")]
    [DataRow(WeekDayOfMonthSpecialOptions.MonthSelection, null, "")]
    public void GetTimeStampsChecksOptions(WeekDayOfMonthSpecialOptions options, string optionsData, string expected)
    {
        var timeStamps = GetTimeStamps(new WeekDayOfMonthData
                                       {
                                           DayOfWeek = DayOfWeek.Friday,
                                           OccurenceCount = 2,
                                           Options = options,
                                           OptionsData = optionsData
                                       });

        Assert.AreEqual(expected, string.Join(",", timeStamps.Select(obj => obj[5..7])));
    }

    /// <summary>
    /// Get the time stamps of all appointments at 20:30 beginning in January 2026
    /// </summary>
    /// <param name="data">Data of the schedule</param>
    /// <returns>Formatted time stamps</returns>
    private static string[] GetTimeStamps(WeekDayOfMonthData data)
    {
        return WeekDayOfMonthSchedule.GetTimeStamps(data, new DateTime(2026, 1, 1), new TimeSpan(20, 30, 0))
                                     .Select(obj => obj.ToString("yyyy-MM-dd HH:mm"))
                                     .ToArray();
    }

    #endregion // Methods
}