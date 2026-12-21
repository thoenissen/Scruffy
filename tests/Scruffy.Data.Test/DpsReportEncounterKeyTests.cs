using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Data.Enumerations.DpsReport;
using Scruffy.Data.Services.DpsReport;

namespace Scruffy.Data.Test;

/// <summary>
/// Tests for <see cref="DpsReportEncounterKey"/>
/// </summary>
[TestClass]
public class DpsReportEncounterKeyTests
{
    #region Methods

    /// <summary>
    /// Boss IDs are mapped to their group, sub group and encounter
    /// </summary>
    /// <param name="bossId">Boss ID</param>
    /// <param name="group">Expected group</param>
    /// <param name="subGroup">Expected sub group</param>
    /// <param name="encounter">Expected encounter</param>
    [TestMethod]
    [DataRow(17021, DpsReportGroup.Fractals, DpsReportSubGroup.Nightmare, DpsReportEncounterTarget.MAMA)]
    [DataRow(15438, DpsReportGroup.HeartsOfThorns, DpsReportSubGroup.SpiritVale, DpsReportEncounterTarget.ValeGuardian)]
    [DataRow(19450, DpsReportGroup.PathOfFire, DpsReportSubGroup.HallOfChains, DpsReportEncounterTarget.Dhuum)]
    public void FromBossIdMapsKnownBosses(long bossId, DpsReportGroup group, DpsReportSubGroup subGroup, DpsReportEncounterTarget encounter)
    {
        var key = DpsReportEncounterKey.FromBossId(bossId);

        Assert.AreEqual(group, key.Group);
        Assert.AreEqual(subGroup, key.SubGroup);
        Assert.AreEqual(encounter, key.Encounter);
    }

    /// <summary>
    /// Keys are used for grouping, therefore they are compared by value
    /// </summary>
    [TestMethod]
    public void KeysAreComparedByValue()
    {
        var key = DpsReportEncounterKey.FromBossId(15438);
        var sameKey = DpsReportEncounterKey.FromBossId(15438);
        var otherKey = DpsReportEncounterKey.FromBossId(19450);

        Assert.AreEqual(key, sameKey);
        Assert.AreEqual(key.GetHashCode(), sameKey.GetHashCode());
        Assert.AreNotEqual(key, otherKey);
    }

    #endregion // Methods
}