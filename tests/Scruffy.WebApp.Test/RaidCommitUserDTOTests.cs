using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.WebApp.DTOs.Raid;

namespace Scruffy.WebApp.Test;

/// <summary>
/// Tests for <see cref="RaidCommitUserDTO"/>
/// </summary>
[TestClass]
public class RaidCommitUserDTOTests
{
    #region Methods

    /// <summary>
    /// The points depend on the participation status
    /// </summary>
    /// <param name="status">Participation status</param>
    /// <param name="expected">Expected points</param>
    [TestMethod]
    [DataRow(RaidParticipationStatus.Played, 2.0)]
    [DataRow(RaidParticipationStatus.Substitute, 6.0)]
    [DataRow(RaidParticipationStatus.NoShow, -2.0)]
    [DataRow(RaidParticipationStatus.LateRegistration, 0.0)]
    [DataRow(RaidParticipationStatus.Removed, 0.0)]
    public void PointsAreCalculatedFromStatus(RaidParticipationStatus status, double expected)
    {
        var user = new RaidCommitUserDTO
                   {
                       ParticipationPoints = 2.0,
                       Status = status
                   };

        Assert.AreEqual(expected, user.Points);
    }

    /// <summary>
    /// Points set explicitly win over the calculated points until they are reset
    /// </summary>
    [TestMethod]
    public void ExplicitPointsOverrideCalculatedPoints()
    {
        var user = new RaidCommitUserDTO
                   {
                       ParticipationPoints = 2.0,
                       Status = RaidParticipationStatus.Played,
                       Points = 5.0
                   };

        Assert.AreEqual(5.0, user.Points);

        user.Points = null;

        Assert.AreEqual(2.0, user.Points);
    }

    #endregion // Methods
}