using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Data.Services.Guild;
using Scruffy.Services.Guild;

namespace Scruffy.Services.Test.Guild;

/// <summary>
/// Tests for <see cref="GuildSpecialRankEvaluator"/>
/// </summary>
[TestClass]
public class GuildSpecialRankEvaluatorTests
{
    #region Methods

    /// <summary>
    /// Every matching role grants its points
    /// </summary>
    /// <param name="roleIds">Ids of the roles of the user</param>
    /// <param name="expected">Expected points</param>
    [TestMethod]
    [DataRow(new[] { 3UL }, new double[0])]
    [DataRow(new[] { 1UL, 3UL }, new[] { 1.5 })]
    [DataRow(new[] { 2UL, 1UL }, new[] { 1.5, -2.0 })]
    [DataRow(new[] { 1UL, 2UL, 9UL }, new double[0])]
    public void GetRolePointsReturnsPointsOfMatchingRoles(ulong[] roleIds, double[] expected)
    {
        var configuration = new GuildSpecialRankPointsConfigurationData
                            {
                                IgnoreRoles = [8, 9],
                                Roles = [
                                            new GuildSpecialRankRolePointsData
                                            {
                                                DiscordRoleId = 1,
                                                Points = 1.5
                                            },
                                            new GuildSpecialRankRolePointsData
                                            {
                                                DiscordRoleId = 2,
                                                Points = -2
                                            }
                                        ]
                            };

        Assert.AreSequenceEqual(expected, GuildSpecialRankEvaluator.GetRolePoints(configuration, roleIds));
    }

    /// <summary>
    /// The role is granted above the grant threshold, kept above the remove threshold and otherwise revoked
    /// </summary>
    /// <param name="userId">Id of the user: 1 is above the grant threshold, 2 only above the remove threshold and 3 below both</param>
    /// <param name="roleIds">Ids of the roles of the user</param>
    /// <param name="expected">Expected result</param>
    [TestMethod]
    [DataRow(1UL, new ulong[0], true)]
    [DataRow(2UL, new ulong[0], null)]
    [DataRow(3UL, new ulong[0], null)]
    [DataRow(1UL, new[] { 5UL }, null)]
    [DataRow(2UL, new[] { 5UL }, null)]
    [DataRow(3UL, new[] { 5UL }, false)]
    [DataRow(1UL, new[] { 9UL }, null)]
    [DataRow(3UL, new[] { 5UL, 9UL }, null)]
    public void IsRoleToBeGrantedChecksThresholds(ulong userId, ulong[] roleIds, bool? expected)
    {
        var configuration = new GuildSpecialRankRoleConfigurationData
                            {
                                DiscordRoleId = 5,
                                IgnoreRoles = [9],
                                Users = [
                                            new GuildSpecialRankUserData
                                            {
                                                Id = 1,
                                                IsGrantRole = true
                                            },
                                            new GuildSpecialRankUserData
                                            {
                                                Id = 2
                                            }
                                        ]
                            };

        Assert.AreEqual(expected, GuildSpecialRankEvaluator.IsRoleToBeGranted(configuration, userId, roleIds));
    }

    #endregion // Methods
}