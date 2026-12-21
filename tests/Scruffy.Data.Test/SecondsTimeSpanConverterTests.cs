using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Newtonsoft.Json;

using Scruffy.Data.Converter;

namespace Scruffy.Data.Test;

/// <summary>
/// Tests for <see cref="SecondsTimeSpanConverter"/>
/// </summary>
[TestClass]
public class SecondsTimeSpanConverterTests
{
    #region Methods

    /// <summary>
    /// Whole, fractional and missing seconds can be read
    /// </summary>
    /// <param name="json">JSON value</param>
    /// <param name="expectedMilliseconds">Expected duration in milliseconds</param>
    [TestMethod]
    [DataRow("90", 90_000)]
    [DataRow("1.5", 1_500)]
    [DataRow("null", 0)]
    public void ReadJsonConvertsSeconds(string json, int expectedMilliseconds)
    {
        var duration = JsonConvert.DeserializeObject<TimeSpan>(json, new SecondsTimeSpanConverter());

        Assert.AreEqual(TimeSpan.FromMilliseconds(expectedMilliseconds), duration);
    }

    #endregion // Methods
}