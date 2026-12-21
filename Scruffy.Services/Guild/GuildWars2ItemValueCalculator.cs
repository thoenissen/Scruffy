using Scruffy.Data.Entity;
using Scruffy.Data.Services.Guild;
using Scruffy.Services.Core;
using Scruffy.Services.Core.Localization;
using Scruffy.Services.WebApi;

namespace Scruffy.Services.Guild;

/// <summary>
/// Item value calculation
/// </summary>
public sealed class GuildWars2ItemValueCalculator : LocatedServiceBase, IDisposable
{
    #region Fields

    /// <summary>
    /// Item data
    /// </summary>
    private readonly IGuildWars2ItemDataSource _itemData;

    /// <summary>
    /// Connector
    /// </summary>
    private readonly GuildWars2ApiConnector _connector;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="localizationService">Localization service</param>
    /// <param name="dbFactory">Repository factory</param>
    public GuildWars2ItemValueCalculator(LocalizationService localizationService, RepositoryFactory dbFactory)
        : base(localizationService)
    {
        _connector = new GuildWars2ApiConnector(null);
        _itemData = new GuildWars2ItemDataSource(dbFactory, _connector);
    }

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="localizationService">Localization service</param>
    /// <param name="itemData">Item data</param>
    public GuildWars2ItemValueCalculator(LocalizationService localizationService, IGuildWars2ItemDataSource itemData)
        : base(localizationService)
    {
        _itemData = itemData;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Get item values
    /// </summary>
    /// <param name="itemId">Item Id</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task<List<ItemValue>> GetItemValues(int itemId)
    {
        var items = new List<ItemValue>();

        var startItem = await GetValue(itemId, items).ConfigureAwait(false);

        startItem.Count = 1;

        return items;
    }

    /// <summary>
    /// Get value
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <param name="itemValues">Item values</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task<ItemValue> GetValue(int itemId, List<ItemValue> itemValues)
    {
        var itemValue = new ItemValue
                        {
                            Id = itemId
                        };

        itemValues.Add(itemValue);

        var customValue = await _itemData.GetCustomValue(itemId).ConfigureAwait(false);

        if (customValue != null)
        {
            itemValue.Value = itemId;
        }

        var item = await _itemData.GetItem(itemId).ConfigureAwait(false);

        if (item != null)
        {
            itemValue.Name = item.Name;

            if (itemValue.Value == null)
            {
                if (item.Flags?.Any(obj => obj is "SoulbindOnAcquire" or "AccountBound") != true)
                {
                    var tradingPostValue = await _itemData.GetTradingPostPrice(itemId).ConfigureAwait(false);

                    if (tradingPostValue?.TradingPostSellValue.UnitPrice > 0)
                    {
                        itemValue.Value = tradingPostValue.TradingPostSellValue.UnitPrice;
                    }
                    else if (item.VendorValue > 0)
                    {
                        itemValue.Value = item.VendorValue.Value;
                    }
                }

                if (itemValue.Value == null)
                {
                    var recipe = await _itemData.GetRecipe(itemId).ConfigureAwait(false);

                    if (recipe != null)
                    {
                        if (recipe.Ingredients?.Count > 0)
                        {
                            foreach (var ingredient in recipe.Ingredients)
                            {
                                var subItem = await GetValue(ingredient.ItemId, itemValues).ConfigureAwait(false);

                                subItem.Count = ingredient.Count;
                            }
                        }

                        if (recipe.GuildIngredients?.Count > 0)
                        {
                            foreach (var ingredient in recipe.GuildIngredients)
                            {
                                var upgradeItemId = _itemData.GetUpgradeItemId(ingredient.UpgradeId);

                                if (upgradeItemId != null)
                                {
                                    var subItem = await GetValue(upgradeItemId.Value, itemValues).ConfigureAwait(false);

                                    subItem.Count = ingredient.Count;
                                }
                                else
                                {
                                    itemValues.Add(new ItemValue
                                                   {
                                                       IsUpgrade = true,
                                                       Id = ingredient.UpgradeId,
                                                       Name = "Missing upgrade conversion"
                                                   });
                                }
                            }
                        }
                    }
                    else
                    {
                        itemValue.ErrorMessage = "Missing recipe";
                    }
                }
            }
        }
        else
        {
            itemValue.Name = "?";
            itemValue.ErrorMessage = "Unknown item";
        }

        return itemValue;
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _connector?.Dispose();
    }

    #endregion // IDisposable
}