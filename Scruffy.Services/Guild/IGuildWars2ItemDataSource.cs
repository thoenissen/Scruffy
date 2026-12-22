using Scruffy.Data.Json.GuildWars2.Items;
using Scruffy.Data.Json.GuildWars2.TradingPost;
using Scruffy.Data.Services.Guild;

namespace Scruffy.Services.Guild;

/// <summary>
/// Data required to calculate the value of an item
/// </summary>
public interface IGuildWars2ItemDataSource
{
    #region Methods

    /// <summary>
    /// Get the custom value of an item
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <returns>Custom value or <see langword="null"/> if none is configured</returns>
    public Task<CustomValueData> GetCustomValue(int itemId);

    /// <summary>
    /// Get an item
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <returns>Item or <see langword="null"/> if it is unknown</returns>
    public Task<Item> GetItem(int itemId);

    /// <summary>
    /// Get the trading post price of an item
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <returns>Price or <see langword="null"/> if the item is not traded</returns>
    public Task<TradingPostItemPrice> GetTradingPostPrice(int itemId);

    /// <summary>
    /// Get the recipe of an item. Custom recipes take precedence.
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <returns>Recipe or <see langword="null"/> if there is none</returns>
    public Task<ItemRecipe> GetRecipe(int itemId);

    /// <summary>
    /// Get the item which corresponds to a guild upgrade
    /// </summary>
    /// <param name="upgradeId">Upgrade ID</param>
    /// <returns>Item ID or <see langword="null"/> if there is no conversion</returns>
    public int? GetUpgradeItemId(int upgradeId);

    #endregion // Methods
}