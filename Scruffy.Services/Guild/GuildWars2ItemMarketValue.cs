using Scruffy.Data.Json.GuildWars2.Items;

namespace Scruffy.Services.Guild;

/// <summary>
/// Determines what an item is worth when it is sold
/// </summary>
public static class GuildWars2ItemMarketValue
{
    #region Methods

    /// <summary>
    /// Get the trading post price or, if there is none, the vendor value of an item
    /// </summary>
    /// <param name="itemData">Item data</param>
    /// <param name="item">Item</param>
    /// <param name="itemId">Item ID</param>
    /// <returns>Value or <see langword="null"/> if the item can't be sold</returns>
    public static async Task<long?> GetValue(IGuildWars2ItemDataSource itemData, Item item, int itemId)
    {
        if (item.Flags?.Any(obj => obj is "SoulbindOnAcquire" or "AccountBound") == true)
        {
            return null;
        }

        var price = await itemData.GetTradingPostPrice(itemId).ConfigureAwait(false);

        if (price?.TradingPostSellValue.UnitPrice > 0)
        {
            return price.TradingPostSellValue.UnitPrice;
        }

        return item.VendorValue > 0
                   ? item.VendorValue
                   : null;
    }

    #endregion // Methods
}