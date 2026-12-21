using Scruffy.Data.Json.GuildWars2.Guild;

namespace Scruffy.Services.Guild;

/// <summary>
/// Evaluates the content of a guild stash
/// </summary>
public static class GuildStashEvaluator
{
    #region Constants

    /// <summary>
    /// Number of slots per row
    /// </summary>
    private const int ColumnCount = 10;

    /// <summary>
    /// Maximum count of an item per slot
    /// </summary>
    private const int MaximumCount = 250;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Get the items which occupy more than one slot without filling it
    /// </summary>
    /// <param name="slots">Slots</param>
    /// <returns>Items and the positions of their slots, sorted by column and row</returns>
    public static List<(int ItemId, List<(int Column, int Row)> Positions)> GetDuplicates(List<GuildStashSlot> slots)
    {
        var partialSlots = new List<(int ItemId, int Column, int Row)>();
        var slotIndex = 0;

        foreach (var slot in slots)
        {
            if (slot is { Count: < MaximumCount })
            {
                partialSlots.Add((slot.ItemId, (slotIndex % ColumnCount) + 1, (slotIndex / ColumnCount) + 1));
            }

            slotIndex++;
        }

        return partialSlots.GroupBy(obj => obj.ItemId, obj => (obj.Column, obj.Row))
                           .Where(obj => obj.Count() > 1)
                           .Select(obj => (obj.Key,
                                           obj.OrderBy(obj2 => obj2.Column)
                                              .ThenBy(obj2 => obj2.Row)
                                              .ToList()))
                           .ToList();
    }

    #endregion // Methods
}