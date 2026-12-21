using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.Core.Extensions;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="DateTimeExtensions"/>
/// </summary>
[TestClass]
public class DateTimeExtensionsTests
{
    #region Methods

    /// <summary>
    /// Days around the turn of the year belong to the ISO 8601 week of their Thursday
    /// </summary>
    /// <param name="year">Year</param>
    /// <param name="month">Month</param>
    /// <param name="day">Day</param>
    /// <param name="expected">Expected week</param>
    [TestMethod]
    [DataRow(2024, 12, 29, 52)]
    [DataRow(2024, 12, 30, 1)]
    [DataRow(2025, 1, 5, 1)]
    [DataRow(2025, 1, 6, 2)]
    [DataRow(2020, 12, 31, 53)]
    [DataRow(2021, 1, 3, 53)]
    [DataRow(2021, 1, 4, 1)]
    public void GetIso8601WeekOfYearAtTurnOfYear(int year, int month, int day, int expected)
    {
        Assert.AreEqual(expected, new DateTime(year, month, day).GetIso8601WeekOfYear());
    }

    #endregion // Methods
}