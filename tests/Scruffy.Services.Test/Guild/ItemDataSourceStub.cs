using System.Collections.Generic;
using System.Threading.Tasks;

using Scruffy.Data.Json.GuildWars2.Items;
using Scruffy.Data.Json.GuildWars2.TradingPost;
using Scruffy.Data.Services.Guild;
using Scruffy.Services.Guild;

namespace Scruffy.Services.Test.Guild;

/// <summary>
/// Item data which is held in memory
/// </summary>
internal class ItemDataSourceStub : IGuildWars2ItemDataSource
{
    #region Properties

    /// <summary>
    /// Custom values
    /// </summary>
    public Dictionary<int, CustomValueData> CustomValues { get; } = [];

    /// <summary>
    /// Items
    /// </summary>
    public Dictionary<int, Item> Items { get; } = [];

    /// <summary>
    /// Unit prices of the trading post
    /// </summary>
    public Dictionary<int, int> TradingPostPrices { get; } = [];

    /// <summary>
    /// Recipes
    /// </summary>
    public Dictionary<int, ItemRecipe> Recipes { get; } = [];

    /// <summary>
    /// Items by guild upgrade
    /// </summary>
    public Dictionary<int, int> UpgradeItems { get; } = [];

    /// <summary>
    /// IDs of all requested items
    /// </summary>
    public List<int> RequestedItems { get; } = [];

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Add an item
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <param name="vendorValue">Vendor value</param>
    /// <param name="flags">Flags</param>
    public void AddItem(int itemId, long? vendorValue = null, params string[] flags)
    {
        Items[itemId] = new Item
                        {
                            Id = itemId,
                            Name = $"Item {itemId}",
                            VendorValue = vendorValue,
                            Flags = [.. flags]
                        };
    }

    /// <summary>
    /// Add a recipe
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <param name="outputCount">Number of created items</param>
    /// <param name="ingredients">Ingredients</param>
    /// <param name="guildIngredients">Guild upgrades used as ingredients</param>
    public void AddRecipe(int itemId, int outputCount, List<(int ItemId, int Count)> ingredients, List<(int UpgradeId, int Count)> guildIngredients = null)
    {
        Recipes[itemId] = new ItemRecipe
                          {
                              OutputItemCount = outputCount,
                              Ingredients = ingredients?.ConvertAll(obj => new ItemIngredient
                                                                           {
                                                                               ItemId = obj.ItemId,
                                                                               Count = obj.Count
                                                                           }),
                              GuildIngredients = guildIngredients?.ConvertAll(obj => new GuildIngredient
                                                                                     {
                                                                                         UpgradeId = obj.UpgradeId,
                                                                                         Count = obj.Count
                                                                                     })
                          };
    }

    /// <summary>
    /// Add a custom value
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <param name="value">Value</param>
    /// <param name="isThresholdActivated">Is the value relevant for the threshold?</param>
    public void AddCustomValue(int itemId, long value, bool isThresholdActivated = false)
    {
        CustomValues[itemId] = new CustomValueData
                               {
                                   ItemId = itemId,
                                   Value = value,
                                   IsCustomValueThresholdActivated = isThresholdActivated
                               };
    }

    #endregion // Methods

    #region IGuildWars2ItemDataSource

    /// <inheritdoc/>
    public Task<CustomValueData> GetCustomValue(int itemId)
    {
        return Task.FromResult(CustomValues.GetValueOrDefault(itemId));
    }

    /// <inheritdoc/>
    public Task<Item> GetItem(int itemId)
    {
        RequestedItems.Add(itemId);

        return Task.FromResult(Items.GetValueOrDefault(itemId));
    }

    /// <inheritdoc/>
    public Task<TradingPostItemPrice> GetTradingPostPrice(int itemId)
    {
        return Task.FromResult(TradingPostPrices.TryGetValue(itemId, out var price)
                                   ? new TradingPostItemPrice
                                     {
                                         Id = itemId,
                                         TradingPostSellValue = new TradingPostSellValue
                                                                {
                                                                    UnitPrice = price
                                                                }
                                     }
                                   : null);
    }

    /// <inheritdoc/>
    public Task<ItemRecipe> GetRecipe(int itemId)
    {
        return Task.FromResult(Recipes.GetValueOrDefault(itemId));
    }

    /// <inheritdoc/>
    public int? GetUpgradeItemId(int upgradeId)
    {
        return UpgradeItems.TryGetValue(upgradeId, out var itemId) ? itemId : null;
    }

    #endregion // IGuildWars2ItemDataSource
}