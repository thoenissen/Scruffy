using Scruffy.Data.Enumerations.General;
using Scruffy.Data.Json.GuildWars2.Items;
using Scruffy.Services.Core;
using Scruffy.Services.Guild.Jobs;

namespace Scruffy.Services.Guild;

/// <summary>
/// Calculation of the item values for <see cref="GuildDonationCalculationJob"/>
/// </summary>
public class GuildDonationItemValueCalculator
{
    #region Fields

    /// <summary>
    /// Item data
    /// </summary>
    private readonly IGuildWars2ItemDataSource _itemData;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="itemData">Item data</param>
    public GuildDonationItemValueCalculator(IGuildWars2ItemDataSource itemData)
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
    public async Task<(long Value, bool IsDonationThresholdRelevant)?> GetValue(int itemId)
    {
        var customValue = await _itemData.GetCustomValue(itemId).ConfigureAwait(false);

        if (customValue != null)
        {
            return (customValue.Value, customValue.IsCustomValueThresholdActivated);
        }

        var item = await _itemData.GetItem(itemId).ConfigureAwait(false);

        if (item == null)
        {
            LogError("Unknown item", itemId);

            return null;
        }

        var value = await GuildWars2ItemMarketValue.GetValue(_itemData, item, itemId).ConfigureAwait(false)
                        ?? await GetRecipeValue(itemId).ConfigureAwait(false);

        return value == null
                   ? null
                   : (value.Value, false);
    }

    /// <summary>
    /// Write an error to the log
    /// </summary>
    /// <param name="message">Message</param>
    /// <param name="itemId">ID of the affected item</param>
    private static void LogError(string message, int itemId)
    {
        LoggingService.AddServiceLogEntry(LogEntryLevel.Error,
                                          nameof(GuildDonationCalculationJob),
                                          message,
                                          itemId.ToString());
    }

    /// <summary>
    /// Calculate the value of an item by the ingredients of its recipe
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <returns>Value or <see langword="null"/> if it is unknown</returns>
    private async Task<long?> GetRecipeValue(int itemId)
    {
        var recipe = await _itemData.GetRecipe(itemId).ConfigureAwait(false);

        if (recipe == null)
        {
            LogError("Item value calculation failed", itemId);

            return null;
        }

        var ingredientsValue = await GetIngredientsValue(recipe.Ingredients).ConfigureAwait(false);
        var guildIngredientsValue = await GetGuildIngredientsValue(recipe.GuildIngredients).ConfigureAwait(false);

        return (ingredientsValue + guildIngredientsValue) / recipe.OutputItemCount;
    }

    /// <summary>
    /// Calculate the total value of items
    /// </summary>
    /// <param name="ingredients">Items</param>
    /// <returns>Value or <see langword="null"/> if the value of an item is unknown</returns>
    private async Task<long?> GetIngredientsValue(List<ItemIngredient> ingredients)
    {
        long? totalValue = 0;

        foreach (var ingredient in ingredients ?? [])
        {
            var value = await GetValue(ingredient.ItemId).ConfigureAwait(false);

            if (value == null)
            {
                return null;
            }

            totalValue += value.Value.Value * ingredient.Count;
        }

        return totalValue;
    }

    /// <summary>
    /// Calculate the total value of guild upgrades
    /// </summary>
    /// <param name="ingredients">Guild upgrades</param>
    /// <returns>Value or <see langword="null"/> if the value of a guild upgrade is unknown</returns>
    private async Task<long?> GetGuildIngredientsValue(List<GuildIngredient> ingredients)
    {
        long? totalValue = 0;

        foreach (var ingredient in ingredients ?? [])
        {
            var itemId = _itemData.GetUpgradeItemId(ingredient.UpgradeId);

            if (itemId == null)
            {
                return null;
            }

            // An unknown value doesn't end the loop: the remaining items are still evaluated and logged if they are unknown
            var value = await GetValue(itemId.Value).ConfigureAwait(false);

            totalValue += value?.Value * ingredient.Count;
        }

        return totalValue;
    }

    #endregion // Methods
}