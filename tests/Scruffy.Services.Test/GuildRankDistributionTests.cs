using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Data.Services.Guild;
using Scruffy.Services.Guild;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="GuildRankDistribution"/>
/// </summary>
[TestClass]
public class GuildRankDistributionTests
{
    #region Methods

    /// <summary>
    /// The best users receive the rank with the lowest order, until its share of the members is used up
    /// </summary>
    [TestMethod]
    public void TakeSlotDistributesRanksByPercentage()
    {
        var ranks = CreateRanks(0.2, 0.3, 0.5);

        Assert.AreSequenceEqual([1, 1, 2, 2, 2, 3, 3, 3, 3, 3], TakeSlots(ranks, 10));
    }

    /// <summary>
    /// Half slots are rounded up
    /// </summary>
    [TestMethod]
    public void TakeSlotRoundsHalfSlotsAwayFromZero()
    {
        var ranks = CreateRanks(0.5, 0.5);

        Assert.AreSequenceEqual([1, 1, 1, 2, 2], TakeSlots(ranks, 5));
    }

    /// <summary>
    /// A rank without slots is only skipped if it is the first one, otherwise it is still assigned once (existing behavior)
    /// </summary>
    [TestMethod]
    public void TakeSlotAssignsFollowingRankWithoutSlotsOnce()
    {
        var ranks = CreateRanks(0.0, 0.25, 0.0, 0.75);

        Assert.AreSequenceEqual([2, 3, 4, 4], TakeSlots(ranks, 4));
    }

    /// <summary>
    /// There is no rank left for a user if the shares don't cover all users (existing behavior)
    /// </summary>
    [TestMethod]
    public void TakeSlotThrowsWithoutRemainingRank()
    {
        var distribution = new GuildRankDistribution(CreateRanks(0.5), 2);

        distribution.TakeSlot();

        Assert.ThrowsExactly<InvalidOperationException>(() => distribution.TakeSlot());
    }

    /// <summary>
    /// A guild without ranks is rejected, even without users (existing behavior)
    /// </summary>
    [TestMethod]
    public void ConstructorThrowsWithoutRanks()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => new GuildRankDistribution([], 0));
    }

    /// <summary>
    /// A user moves one rank at a time and starts with the rank of the highest order
    /// </summary>
    /// <param name="currentRankId">Id of the current rank</param>
    /// <param name="earnedRankId">Id of the earned rank</param>
    /// <param name="expected">Id of the expected rank</param>
    [TestMethod]
    [DataRow(null, 1, 4)]
    [DataRow(99, 1, 4)]
    [DataRow(4, 1, 3)]
    [DataRow(1, 4, 2)]
    [DataRow(3, 2, 2)]
    [DataRow(2, 3, 3)]
    [DataRow(2, 2, 2)]
    public void GetNextRankIdMovesOneRank(int? currentRankId, int earnedRankId, int expected)
    {
        var distribution = new GuildRankDistribution(CreateRanks(0.25, 0.25, 0.25, 0.25), 4);
        var earnedRank = new GuildRankAssignmentData
                         {
                             RankId = earnedRankId,
                             Order = earnedRankId
                         };

        Assert.AreEqual(expected, distribution.GetNextRankId(currentRankId, earnedRank));
    }

    /// <summary>
    /// A gap in the order of the ranks leads to an invalid rank (existing behavior)
    /// </summary>
    [TestMethod]
    public void GetNextRankIdReturnsZeroForGapInOrder()
    {
        var ranks = CreateRanks(0.5, 0.0, 0.5);

        ranks.RemoveAll(obj => obj.Id == 2);

        var distribution = new GuildRankDistribution(ranks, 2);

        Assert.AreEqual(0, distribution.GetNextRankId(3, distribution.TakeSlot()));
    }

    /// <summary>
    /// Create ranks. The ID and the order of the ranks count up from one.
    /// </summary>
    /// <param name="percentages">Share of the members per rank</param>
    /// <returns>Ranks, beginning with the highest order</returns>
    private static List<GuildRankDistributionData> CreateRanks(params double[] percentages)
    {
        return percentages.Select((obj, index) => new GuildRankDistributionData
                                                  {
                                                      Id = index + 1,
                                                      Order = index + 1,
                                                      Percentage = obj
                                                  })
                          .Reverse()
                          .ToList();
    }

    /// <summary>
    /// Take a slot for every user
    /// </summary>
    /// <param name="ranks">Ranks</param>
    /// <param name="userCount">Number of users</param>
    /// <returns>Ids of the ranks</returns>
    private static List<int> TakeSlots(List<GuildRankDistributionData> ranks, int userCount)
    {
        var distribution = new GuildRankDistribution(ranks, userCount);

        return Enumerable.Range(0, userCount)
                         .Select(_ => distribution.TakeSlot().RankId)
                         .ToList();
    }

    #endregion // Methods
}