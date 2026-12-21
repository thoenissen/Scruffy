using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.GuildWars2;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="DpsReportAnalyzer"/>
/// </summary>
[TestClass]
public class DpsReportAnalyzerTests
{
    #region Methods

    /// <summary>
    /// Bosses are ordered within their wing, unknown bosses have no order
    /// </summary>
    /// <param name="bossId">Boss ID</param>
    /// <param name="expected">Expected order</param>
    [TestMethod]
    [DataRow(15438, 1)]
    [DataRow(15429, 2)]
    [DataRow(15375, 3)]
    [DataRow(-1, 0)]
    public void GetBossOrderReturnsPositionWithinWing(int bossId, int expected)
    {
        Assert.AreEqual(expected, DpsReportAnalyzer.GetBossOrder(bossId));
    }

    /// <summary>
    /// The encounter overview is not empty
    /// </summary>
    [TestMethod]
    public void GetEncountersReturnsExpansions()
    {
        Assert.IsNotEmpty(DpsReportAnalyzer.GetEncounters());
    }

    #endregion // Methods
}