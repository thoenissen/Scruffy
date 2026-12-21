using System.Collections.Generic;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Data.Json.GuildWars2.Items;
using Scruffy.Data.Json.GuildWars2.TradingPost;
using Scruffy.Data.Services.Guild;
using Scruffy.Services.Guild;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="GuildDonationItemValueCalculator"/>
/// </summary>
[TestClass]
public class GuildDonationItemValueCalculatorTests
{
    #region Constants

    /// <summary>
    /// Id of the item whose value is calculated
    /// </summary>
    private const int ItemId = 1;

    /// <summary>
    /// Id of an ingredient
    /// </summary>
    private const int IngredientId = 2;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Custom values
    /// </summary>
    private readonly List<CustomValueData> _customValues = [];

    /// <summary>
    /// Items
    /// </summary>
    private readonly Dictionary<int, Item> _items = [];

    /// <summary>
    /// Trading post prices
    /// </summary>
    private readonly Dictionary<int, TradingPostItemPrice> _tradingPostValues = [];

    /// <summary>
    /// Recipes
    /// </summary>
    private readonly Dictionary<int, ItemRecipe> _recipes = [];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// A custom value takes precedence over the trading post and keeps its threshold flag
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task CustomValueTakesPrecedence()
    {
        AddItem(ItemId, 500, 20);

        _customValues.Add(new CustomValueData
                          {
                              ItemId = ItemId,
                              Value = 42,
                              IsCustomValueThresholdActivated = true
                          });

        Assert.AreEqual((42L, true), await GetValue().ConfigureAwait(false));
    }

    /// <summary>
    /// The trading post price is used before the vendor value
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task TradingPostPriceIsUsedBeforeVendorValue()
    {
        AddItem(ItemId, 500, 20);

        Assert.AreEqual((500L, false), await GetValue().ConfigureAwait(false));
    }

    /// <summary>
    /// The vendor value is used if the item has no trading post price
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task VendorValueIsUsedWithoutTradingPostPrice()
    {
        AddItem(ItemId, 0, 20);

        Assert.AreEqual((20L, false), await GetValue().ConfigureAwait(false));
    }

    /// <summary>
    /// The value of an account bound item is the value of its ingredients per crafted item
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task AccountBoundItemIsCalculatedFromRecipe()
    {
        AddItem(ItemId, 500, 20, "AccountBound");
        AddItem(IngredientId, 30, 0);

        _recipes[ItemId] = new ItemRecipe
                           {
                               Ingredients = [
                                                 new ItemIngredient
                                                 {
                                                     ItemId = IngredientId,
                                                     Count = 4
                                                 }
                                             ],
                               OutputItemCount = 2
                           };

        Assert.AreEqual((60L, false), await GetValue().ConfigureAwait(false));
    }

    /// <summary>
    /// Add an item
    /// </summary>
    /// <param name="itemId">Id of the item</param>
    /// <param name="tradingPostPrice">Trading post price</param>
    /// <param name="vendorValue">Vendor value</param>
    /// <param name="flags">Flags</param>
    private void AddItem(int itemId, int tradingPostPrice, long vendorValue, params List<string> flags)
    {
        _items[itemId] = new Item
                         {
                             Id = itemId,
                             VendorValue = vendorValue,
                             Flags = flags
                         };

        _tradingPostValues[itemId] = new TradingPostItemPrice
                                     {
                                         Id = itemId,
                                         TradingPostSellValue = new TradingPostSellValue
                                                                {
                                                                    UnitPrice = tradingPostPrice
                                                                }
                                     };
    }

    /// <summary>
    /// Calculate the value. All data is available, therefore neither the database nor the API is accessed.
    /// </summary>
    /// <returns>Value</returns>
    private Task<(long Value, bool IsDonationThresholdRelevant)?> GetValue()
    {
        return new GuildDonationItemValueCalculator(null, null, _customValues, _items, _tradingPostValues, _recipes).GetValue(ItemId);
    }

    #endregion // Methods
}