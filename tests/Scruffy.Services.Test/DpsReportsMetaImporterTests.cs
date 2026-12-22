using System;

using GW2EIDPSReport.DPSReportJsons;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Newtonsoft.Json;

using Scruffy.Data.Enumerations.GuildWars2;
using Scruffy.Services.GuildWars2.DpsReports;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="DpsReportsMetaImporter"/>
/// </summary>
[TestClass]
public class DpsReportsMetaImporterTests
{
    #region Methods

    /// <summary>
    /// The legendary challenge mode takes precedence over the challenge mode
    /// </summary>
    /// <param name="encounter">Encounter</param>
    /// <param name="expected">Expected mode</param>
    [TestMethod]
    [DataRow("""{"isCm":false,"isLegendaryCm":false}""", DpsReportMode.Normal)]
    [DataRow("""{"isCm":true,"isLegendaryCm":false}""", DpsReportMode.ChallengeMode)]
    [DataRow("""{"isCm":true,"isLegendaryCm":true}""", DpsReportMode.LegendaryChallengeMode)]
    [DataRow("""{"isCm":false,"isLegendaryCm":true}""", DpsReportMode.LegendaryChallengeMode)]
    [DataRow("null", DpsReportMode.Normal)]
    public void CreateReportDeterminesMode(string encounter, DpsReportMode expected)
    {
        var upload = JsonConvert.DeserializeObject<DPSReportUploadObject>($$"""{"encounter":{{encounter}}}""");

        Assert.AreEqual(expected, DpsReportsMetaImporter.CreateReport(1, upload).Mode);
    }

    /// <summary>
    /// Missing data is replaced by default values
    /// </summary>
    [TestMethod]
    public void CreateReportUsesDefaultValues()
    {
        var report = DpsReportsMetaImporter.CreateReport(7, new DPSReportUploadObject());

        Assert.AreEqual(7, report.UserId);
        Assert.AreEqual(0, report.BossId);
        Assert.IsFalse(report.IsSuccess);
        Assert.AreEqual(DateTimeOffset.UnixEpoch.LocalDateTime, report.UploadTime);
        Assert.AreEqual(DateTimeOffset.UnixEpoch.LocalDateTime, report.EncounterTime);
        Assert.AreEqual(DpsReportProcessingState.Pending, report.State);
    }

    #endregion // Methods
}