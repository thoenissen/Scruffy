using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.GuildWars2.GameData;
using Scruffy.Data.Enumerations.General;
using Scruffy.Data.Json.GuildWars2.Items;
using Scruffy.Data.Json.GuildWars2.TradingPost;
using Scruffy.Data.Services.Guild;
using Scruffy.Services.Core;
using Scruffy.Services.Guild.Jobs;
using Scruffy.Services.WebApi;

namespace Scruffy.Services.Guild;

/// <summary>
/// Calculation of the item values for <see cref="GuildDonationCalculationJob"/>
/// </summary>
public class GuildDonationItemValueCalculator
{
    #region Fields

    /// <summary>
    /// Repository factory
    /// </summary>
    private readonly RepositoryFactory _dbFactory;

    /// <summary>
    /// Guild Wars 2 API connector
    /// </summary>
    private readonly GuildWars2ApiConnector _connector;

    /// <summary>
    /// Custom values
    /// </summary>
    private readonly List<CustomValueData> _customValues;

    /// <summary>
    /// Items by id
    /// </summary>
    private readonly Dictionary<int, Item> _items;

    /// <summary>
    /// Trading post prices by item id
    /// </summary>
    private readonly Dictionary<int, TradingPostItemPrice> _tradingPostValues;

    /// <summary>
    /// Recipes by output item id
    /// </summary>
    private readonly Dictionary<int, ItemRecipe> _recipes;

    /// <summary>
    /// Item ids by guild upgrade id
    /// </summary>
    private readonly Dictionary<int, int?> _conversions = [];

    /// <summary>
    /// Already calculated values by item id
    /// </summary>
    private readonly Dictionary<int, (long Value, bool IsDonationThresholdRelevant)?> _calculatedValues = [];

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="connector">Guild Wars 2 API connector</param>
    /// <param name="customValues">Custom values</param>
    /// <param name="items">Items by id</param>
    /// <param name="tradingPostValues">Trading post prices by item id</param>
    /// <param name="recipes">Recipes by output item id</param>
    public GuildDonationItemValueCalculator(RepositoryFactory dbFactory,
                                            GuildWars2ApiConnector connector,
                                            List<CustomValueData> customValues,
                                            Dictionary<int, Item> items,
                                            Dictionary<int, TradingPostItemPrice> tradingPostValues,
                                            Dictionary<int, ItemRecipe> recipes)
    {
        _dbFactory = dbFactory;
        _connector = connector;
        _customValues = customValues;
        _items = items;
        _tradingPostValues = tradingPostValues;
        _recipes = recipes;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Get the value of an item
    /// </summary>
    /// <param name="itemId">Id of the item</param>
    /// <returns>Value or <see langword="null"/> if it cannot be determined</returns>
    public async Task<(long Value, bool IsDonationThresholdRelevant)?> GetValue(int itemId)
    {
        if (_calculatedValues.TryGetValue(itemId, out var calculatedValue) == false)
        {
            var customValue = _customValues.FirstOrDefault(obj => obj.ItemId == itemId);

            if (customValue != null)
            {
                calculatedValue = _calculatedValues[itemId] = (customValue.Value, customValue.IsCustomValueThresholdActivated);
            }
            else
            {
                var item = await GetItem(itemId).ConfigureAwait(false);

                if (item != null)
                {
                    calculatedValue = await GetTradingValue(itemId, item).ConfigureAwait(false)
                                          ?? await GetRecipeValue(itemId).ConfigureAwait(false);
                }
                else
                {
                    LoggingService.AddServiceLogEntry(LogEntryLevel.Error,
                                                      nameof(GuildDonationCalculationJob),
                                                      "Unknown item",
                                                      itemId.ToString());
                }
            }
        }

        return calculatedValue;
    }

    /// <summary>
    /// Get the item
    /// </summary>
    /// <param name="itemId">Id of the item</param>
    /// <returns>Item or <see langword="null"/> if it is unknown</returns>
    private async Task<Item> GetItem(int itemId)
    {
        if (_items.TryGetValue(itemId, out var item) == false)
        {
            item = await _connector.GetItem(itemId)
                                   .ConfigureAwait(false);

            if (item == null)
            {
                var itemEntity = _dbFactory.GetRepository<GuildWarsItemRepository>()
                                           .GetQuery()
                                           .FirstOrDefault(obj => obj.ItemId == itemId);

                if (itemEntity != null)
                {
                    item = new Item
                           {
                               Id = itemId,
                               VendorValue = itemEntity.VendorValue
                           };
                }
            }

            _items[itemId] = item;
        }

        return item;
    }

    /// <summary>
    /// Get the value of an item from the trading post or the vendor
    /// </summary>
    /// <param name="itemId">Id of the item</param>
    /// <param name="item">Item</param>
    /// <returns>Value or <see langword="null"/> if the item cannot be sold</returns>
    private async Task<(long Value, bool IsDonationThresholdRelevant)?> GetTradingValue(int itemId, Item item)
    {
        if (item.Flags?.Any(obj => obj is "SoulbindOnAcquire" or "AccountBound") != true)
        {
            if (_tradingPostValues.TryGetValue(itemId, out var tradingPostValue) == false)
            {
                var prices = await _connector.GetTradingPostPrices([itemId])
                                             .ConfigureAwait(false);

                tradingPostValue = _tradingPostValues[itemId] = prices.FirstOrDefault();
            }

            if (tradingPostValue?.TradingPostSellValue.UnitPrice > 0)
            {
                return (tradingPostValue.TradingPostSellValue.UnitPrice, false);
            }
            else if (item.VendorValue > 0)
            {
                return (item.VendorValue.Value, false);
            }
        }

        return null;
    }

    /// <summary>
    /// Get the value of an item from the ingredients of its recipe
    /// </summary>
    /// <param name="itemId">Id of the item</param>
    /// <returns>Value or <see langword="null"/> if it cannot be determined</returns>
    private async Task<(long Value, bool IsDonationThresholdRelevant)?> GetRecipeValue(int itemId)
    {
        if (_recipes.TryGetValue(itemId, out var recipe) == false)
        {
            recipe = await _connector.GetRecipe(itemId)
                                     .ConfigureAwait(false);

            _recipes[itemId] = recipe;
        }

        if (recipe != null)
        {
            long? value = 0;

            if (recipe.Ingredients?.Count > 0)
            {
                foreach (var ingredient in recipe.Ingredients)
                {
                    value += (await GetValue(ingredient.ItemId).ConfigureAwait(false))?.Value * ingredient.Count;

                    if (value == null)
                    {
                        break;
                    }
                }
            }

            if (recipe.GuildIngredients?.Count > 0)
            {
                foreach (var ingredient in recipe.GuildIngredients)
                {
                    if (_conversions.TryGetValue(ingredient.UpgradeId, out var upgradeItemId) == false)
                    {
                        upgradeItemId = _conversions[ingredient.UpgradeId] = _dbFactory.GetRepository<GuildWarsItemGuildUpgradeConversionRepository>()
                                                                                       .GetQuery()
                                                                                       .Where(obj => obj.UpgradeId == ingredient.UpgradeId)
                                                                                       .Select(obj => (int?)obj.ItemId)
                                                                                       .FirstOrDefault();
                    }

                    if (upgradeItemId != null)
                    {
                        value += (await GetValue(upgradeItemId.Value).ConfigureAwait(false))?.Value * ingredient.Count;
                    }
                    else
                    {
                        value = null;

                        break;
                    }
                }
            }

            if (value != null)
            {
                return (value.Value / recipe.OutputItemCount, false);
            }
        }
        else
        {
            LoggingService.AddServiceLogEntry(LogEntryLevel.Error,
                                              nameof(GuildDonationCalculationJob),
                                              "Item value calculation failed",
                                              itemId.ToString());
        }

        return null;
    }

    #endregion // Methods
}