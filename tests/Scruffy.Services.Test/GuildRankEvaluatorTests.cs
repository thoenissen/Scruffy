using System.Collections.Generic;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Data.Entity.Tables.Guild;
using Scruffy.Data.Services.Guild;
using Scruffy.Services.Guild;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="GuildRankEvaluator"/>
/// </summary>
[TestClass]
public class GuildRankEvaluatorTests
{
    #region Methods

    /// <summary>
    /// Only roles of other ranks are obsolete
    /// </summary>
    [TestMethod]
    public void IsObsoleteRoleReturnsTrueOnlyForOtherRanks()
    {
        List<ulong> rankRoles = [10, 20];

        Assert.IsTrue(GuildRankEvaluator.IsObsoleteRole(10, 20, rankRoles));
        Assert.IsFalse(GuildRankEvaluator.IsObsoleteRole(20, 20, rankRoles));
        Assert.IsFalse(GuildRankEvaluator.IsObsoleteRole(30, 20, rankRoles));
    }

    /// <summary>
    /// Without a rank, the roles of all ranks are obsolete
    /// </summary>
    [TestMethod]
    public void IsObsoleteRoleReturnsTrueForAllRanksWithoutAssignment()
    {
        List<ulong> rankRoles = [10, 20];

        Assert.IsTrue(GuildRankEvaluator.IsObsoleteRole(10, null, rankRoles));
        Assert.IsTrue(GuildRankEvaluator.IsObsoleteRole(20, null, rankRoles));
        Assert.IsFalse(GuildRankEvaluator.IsObsoleteRole(30, null, rankRoles));
    }

    /// <summary>
    /// A member with a wrong rank has to get the assigned rank
    /// </summary>
    [TestMethod]
    public void GetRequiredChangesReturnsAssignedRank()
    {
        var changes = GetRequiredChanges("Leader", "Member");

        Assert.AreSequenceEqual([("Member", "Account", 1)], changes);
    }

    /// <summary>
    /// A member with the assigned rank is not changed
    /// </summary>
    [TestMethod]
    public void GetRequiredChangesIgnoresCorrectRank()
    {
        var changes = GetRequiredChanges("Member", "Member");

        Assert.IsEmpty(changes);
    }

    /// <summary>
    /// A member without an assigned rank has to get the rank with the highest order
    /// </summary>
    [TestMethod]
    public void GetRequiredChangesReturnsHighestOrderWithoutAssignment()
    {
        var changes = GetRequiredChanges("Member", null);

        Assert.AreSequenceEqual([("Guest", "Account", 2)], changes);
    }

    /// <summary>
    /// A member without an assigned rank who already has the rank with the highest order is not changed
    /// </summary>
    [TestMethod]
    public void GetRequiredChangesIgnoresHighestOrderWithoutAssignment()
    {
        var changes = GetRequiredChanges("Guest", null);

        Assert.IsEmpty(changes);
    }

    /// <summary>
    /// Get the required changes of a guild with one member and the ranks leader, member, and guest
    /// </summary>
    /// <param name="currentRank">Current rank of the member</param>
    /// <param name="assignedRank">Assigned rank of the member or <see langword="null"/> if there is none</param>
    /// <returns>Required changes</returns>
    private static List<(string Rank, string Name, int Order)> GetRequiredChanges(string currentRank, string assignedRank)
    {
        var assignedRanks = new Dictionary<string, GuildRankEntity>();

        if (assignedRank != null)
        {
            assignedRanks["Account"] = new GuildRankEntity
                                       {
                                           InGameName = assignedRank
                                       };
        }

        return GuildRankEvaluator.GetRequiredChanges(new Dictionary<string, string>
                                                     {
                                                         ["Account"] = currentRank
                                                     },
                                                     assignedRanks,
                                                     new[] { CreateRank("Member", 1), CreateRank("Guest", 2), CreateRank("Leader", 0) }.AsQueryable());
    }

    /// <summary>
    /// Create a rank
    /// </summary>
    /// <param name="name">Name</param>
    /// <param name="order">Order</param>
    /// <returns>Rank</returns>
    private static GuildRankOrderData CreateRank(string name, int order)
    {
        return new GuildRankOrderData
               {
                   InGameName = name,
                   Order = order
               };
    }

    #endregion // Methods
}