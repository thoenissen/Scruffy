using Microsoft.VisualStudio.TestTools.UnitTesting;

using Newtonsoft.Json;

using Scruffy.Data.Enumerations.DpsReport;
using Scruffy.Data.Services.DpsReport;
using Scruffy.Services.GuildWars2.DpsReports;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="DpsReportReportGenerator"/>
/// </summary>
[TestClass]
public class DpsReportReportGeneratorTests
{
    #region Constants

    /// <summary>
    /// ID for the alacrity buff
    /// </summary>
    private const int AlacrityId = 30328;

    /// <summary>
    /// ID for the quickness buff
    /// </summary>
    private const int QuicknessId = 1187;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// The role depends on the generated boon and on the healing attribute, a generation of 15 is not enough
    /// </summary>
    /// <param name="alacrity">Alacrity generation</param>
    /// <param name="quickness">Quickness generation</param>
    /// <param name="healing">Healing attribute</param>
    /// <param name="expectedRole">Expected role</param>
    [TestMethod]
    [DataRow(40.0, 0.0, 10, "Alacrity Healer")]
    [DataRow(40.0, 0.0, 0, "Alacrity DPS")]
    [DataRow(0.0, 40.0, 10, "Quickness Healer")]
    [DataRow(0.0, 40.0, 0, "Quickness DPS")]
    [DataRow(15.0, 15.0, 0, "DPS")]
    [DataRow(15.0, 15.0, 10, "DPS")]
    public void RoleDependsOnBoonAndHealing(double alacrity, double quickness, int healing, string expectedRole)
    {
        var statistics = GetPersonalStatistics(CreatePlayer(alacrity, quickness, healing));

        Assert.AreEqual(expectedRole, statistics.PlayerRole);
    }

    /// <summary>
    /// Alacrity takes precedence over quickness
    /// </summary>
    [TestMethod]
    public void AlacrityTakesPrecedenceOverQuickness()
    {
        var statistics = GetPersonalStatistics(CreatePlayer(20.0, 40.0, 0));

        Assert.AreEqual("Alacrity DPS", statistics.PlayerRole);
        Assert.AreEqual(20.0, statistics.Alacrity);
        Assert.IsNull(statistics.Quickness);
    }

    /// <summary>
    /// The generation is only reported for the boon of the role
    /// </summary>
    [TestMethod]
    public void QuicknessIsReportedWithoutRelevantAlacrity()
    {
        var statistics = GetPersonalStatistics(CreatePlayer(5.0, 40.0, 0));

        Assert.IsNull(statistics.Alacrity);
        Assert.AreEqual(40.0, statistics.Quickness);
    }

    /// <summary>
    /// The DPS is only reported for players without healing
    /// </summary>
    /// <param name="healing">Healing attribute</param>
    /// <param name="expectedDps">Expected DPS</param>
    [TestMethod]
    [DataRow(0, 1234)]
    [DataRow(10, null)]
    public void DpsIsReportedWithoutHealing(int healing, int? expectedDps)
    {
        var statistics = GetPersonalStatistics(CreatePlayer(0.0, 0.0, healing));

        Assert.AreEqual(expectedDps, statistics.PlayerDps);
    }

    /// <summary>
    /// A player without boon data is a DPS player
    /// </summary>
    [TestMethod]
    public void MissingBoonDataResultsInDpsRole()
    {
        var statistics = GetPersonalStatistics(new
                                               {
                                                   Name = "Character",
                                                   Account = "Account.1234"
                                               });

        Assert.AreEqual("DPS", statistics.PlayerRole);
        Assert.IsNull(statistics.PlayerDps);
    }

    /// <summary>
    /// Without a matching account there are only default values
    /// </summary>
    [TestMethod]
    public void UnknownAccountResultsInDefaultValues()
    {
        var statistics = GetPersonalStatistics(new
                                               {
                                                   Name = "Character",
                                                   Account = "Other.1234"
                                               });

        Assert.IsNull(statistics.PlayerCharacterName);
        Assert.AreEqual("DPS", statistics.PlayerRole);
    }

    /// <summary>
    /// Creates the data of a player
    /// </summary>
    /// <param name="alacrity">Alacrity generation</param>
    /// <param name="quickness">Quickness generation</param>
    /// <param name="healing">Healing attribute</param>
    /// <returns>Player data</returns>
    private static object CreatePlayer(double alacrity, double quickness, int healing)
    {
        return new
               {
                   Name = "Character",
                   Account = "Account.1234",
                   Healing = healing,
                   DpsTargets = new[]
                                {
                                    new[]
                                    {
                                        new
                                        {
                                            Dps = 1234
                                        }
                                    }
                                },
                   GroupBuffs = new[]
                                {
                                    CreateBuff(AlacrityId, alacrity),
                                    CreateBuff(QuicknessId, quickness)
                                }
               };
    }

    /// <summary>
    /// Creates the data of a buff
    /// </summary>
    /// <param name="id">ID</param>
    /// <param name="generation">Generation</param>
    /// <returns>Buff data</returns>
    private static object CreateBuff(int id, double generation)
    {
        return new
               {
                   Id = id,
                   BuffData = new[]
                              {
                                  new
                                  {
                                      Generation = generation
                                  }
                              }
               };
    }

    /// <summary>
    /// Gets the personal statistics of a report with one player
    /// </summary>
    /// <param name="player">Player data</param>
    /// <returns>Personal statistics</returns>
    private static PersonalStatistics GetPersonalStatistics(object player)
    {
        var json = JsonConvert.SerializeObject(new
                                               {
                                                   MetaData = new object(),
                                                   FullReport = new
                                                                {
                                                                    Players = new[]
                                                                              {
                                                                                  player
                                                                              }
                                                                }
                                               });
        var report = JsonConvert.DeserializeObject<DpsReport>(json);

        new DpsReportReportGenerator(null, null).FillReportStatistics(report, ["Account.1234"]);

        return report.PersonalStatistics;
    }

    #endregion // Methods
}