using Scruffy.Data.Enumerations.General;
using Scruffy.Services.Core;

namespace Scruffy.Services.Guild;

/// <summary>
/// Calculates the value of donated items
/// </summary>
public class GuildDonationValueCalculator
{
    #region Fields

    /// <summary>
    /// Item data
    /// </summary>
    private readonly IGuildWars2ItemDataSource _itemData;

    /// <summary>
    /// Already calculated values
    /// </summary>
    private readonly Dictionary<int, (long Value, bool IsThresholdRelevant)?> _calculatedValues = [];

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="itemData">Item data</param>
    public GuildDonationValueCalculator(IGuildWars2ItemDataSource itemData)
    {
        _itemData = itemData;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Calculate the value of an item
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <returns>Value and whether it is relevant for the donation threshold, or <see langword="null"/> if the value is unknown</returns>
    public async Task<(long Value, bool IsThresholdRelevant)?> GetValue(int itemId)
    {
        (long Value, bool IsThresholdRelevant)? calculatedValue = null;

        if (_calculatedValues.TryGetValue(itemId, out var cachedValue))
        {
            calculatedValue = cachedValue;
        }
        else
        {
            var customValue = await _itemData.GetCustomValue(itemId).ConfigureAwait(false);

            if (customValue != null)
            {
                calculatedValue = _calculatedValues[itemId] = (customValue.Value, customValue.IsCustomValueThresholdActivated);
            }
            else
            {
                var item = await _itemData.GetItem(itemId).ConfigureAwait(false);

                if (item != null)
                {
                    if (item.Flags?.Any(obj => obj is "SoulbindOnAcquire" or "AccountBound") != true)
                    {
                        var tradingPostValue = await _itemData.GetTradingPostPrice(itemId).ConfigureAwait(false);

                        if (tradingPostValue?.TradingPostSellValue.UnitPrice > 0)
                        {
                            calculatedValue = (tradingPostValue.TradingPostSellValue.UnitPrice, false);
                        }
                        else if (item.VendorValue > 0)
                        {
                            calculatedValue = (item.VendorValue.Value, false);
                        }
                    }

                    if (calculatedValue == null)
                    {
                        var recipe = await _itemData.GetRecipe(itemId).ConfigureAwait(false);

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
                                    var upgradeItemId = _itemData.GetUpgradeItemId(ingredient.UpgradeId);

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
                                calculatedValue = (value.Value / recipe.OutputItemCount, false);
                            }
                        }
                        else
                        {
                            LoggingService.AddServiceLogEntry(LogEntryLevel.Error,
                                                              nameof(Jobs.GuildDonationCalculationJob),
                                                              "Item value calculation failed",
                                                              itemId.ToString());
                        }
                    }
                }
                else
                {
                    LoggingService.AddServiceLogEntry(LogEntryLevel.Error,
                                                      nameof(Jobs.GuildDonationCalculationJob),
                                                      "Unknown item",
                                                      itemId.ToString());
                }
            }
        }

        return calculatedValue;
    }

    #endregion // Methods
}