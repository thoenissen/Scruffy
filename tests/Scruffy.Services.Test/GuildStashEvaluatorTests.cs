using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Data.Json.GuildWars2.Guild;
using Scruffy.Services.Guild;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="GuildStashEvaluator"/>
/// </summary>
[TestClass]
public class GuildStashEvaluatorTests
{
    #region Methods

    /// <summary>
    /// Items in only one slot, full slots and empty slots are not reported
    /// </summary>
    [TestMethod]
    public void GetDuplicatesIgnoresSingleFullAndEmptySlots()
    {
        var duplicates = GuildStashEvaluator.GetDuplicates([CreateSlot(1, 10), null, CreateSlot(2, 250), CreateSlot(2, 249), CreateSlot(3, 250), CreateSlot(3, 250)]);

        Assert.IsEmpty(duplicates);
    }

    /// <summary>
    /// The positions start at one, count the empty slots and are sorted by column before row
    /// </summary>
    [TestMethod]
    public void GetDuplicatesReturnsPositionsByColumn()
    {
        List<GuildStashSlot> slots = [null, null, CreateSlot(1, 5), null, null, null, null, null, null, CreateSlot(2, 1), CreateSlot(1, 249), null, CreateSlot(1, 7)];

        var duplicates = GuildStashEvaluator.GetDuplicates(slots);

        Assert.HasCount(1, duplicates);
        Assert.AreEqual(1, duplicates[0].ItemId);
        Assert.AreSequenceEqual([(1, 2), (3, 1), (3, 2)], duplicates[0].Positions);
    }

    /// <summary>
    /// Create a slot
    /// </summary>
    /// <param name="itemId">Id of the item</param>
    /// <param name="count">Count</param>
    /// <returns>Slot</returns>
    private static GuildStashSlot CreateSlot(int itemId, int count)
    {
        return new GuildStashSlot
               {
                   ItemId = itemId,
                   Count = count
               };
    }

    #endregion // Methods
}