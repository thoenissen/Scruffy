using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.Guild;

namespace Scruffy.Services.Test.Guild;

/// <summary>
/// Tests for <see cref="GuildWars2ItemValueCalculator"/>
/// </summary>
[TestClass]
public class GuildWars2ItemValueCalculatorTests
{
    #region Methods

    /// <summary>
    /// A sellable item is returned without its ingredients
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task GetItemValuesReturnsPriceOfItem()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1, 5);
        data.AddItem(2, 5);
        data.AddRecipe(1, 1, [(2, 2)]);

        var values = await GetItemValues(data).ConfigureAwait(false);

        Assert.AreSequenceEqual(["1 x 1 Item 1 = 5"], values);
    }

    /// <summary>
    /// The trading post price is used before the vendor value
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task GetItemValuesPrefersTradingPostPrice()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1, 5);
        data.TradingPostPrices[1] = 7;

        var values = await GetItemValues(data).ConfigureAwait(false);

        Assert.AreSequenceEqual(["1 x 1 Item 1 = 7"], values);
    }

    /// <summary>
    /// An item with a custom value reports its ID as value (existing behavior)
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task GetItemValuesReturnsIdAsValueOfCustomItem()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1, 5);
        data.AddCustomValue(1, 100);

        var values = await GetItemValues(data).ConfigureAwait(false);

        Assert.AreSequenceEqual(["1 x 1 Item 1 = 1"], values);
    }

    /// <summary>
    /// The ingredients of an item without a price follow the item, including nested ingredients
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task GetItemValuesListsIngredients()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1);
        data.AddItem(2);
        data.AddItem(3, 4);
        data.AddItem(4, 6);
        data.UpgradeItems[40] = 4;
        data.AddRecipe(1, 1, [(2, 2)], [(40, 5)]);
        data.AddRecipe(2, 1, [(3, 3)]);

        var values = await GetItemValues(data).ConfigureAwait(false);

        Assert.AreSequenceEqual(["1 x 1 Item 1 = ", "2 x 2 Item 2 = ", "3 x 3 Item 3 = 4", "5 x 4 Item 4 = 6"], values);
    }

    /// <summary>
    /// A guild upgrade without a corresponding item is listed as such, without its count
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task GetItemValuesReportsMissingUpgradeConversion()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1);
        data.AddItem(4, 6);
        data.UpgradeItems[40] = 4;
        data.AddRecipe(1, 1, null, [(30, 2), (40, 5)]);

        var values = await GetItemValues(data).ConfigureAwait(false);

        Assert.AreSequenceEqual(["1 x 1 Item 1 = ", "0 x 30 Missing upgrade conversion = ", "5 x 4 Item 4 = 6"], values);
    }

    /// <summary>
    /// An unknown item is reported as an error
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task GetItemValuesReportsUnknownItem()
    {
        var data = new ItemDataSourceStub();

        var values = await GetItemValues(data).ConfigureAwait(false);

        Assert.AreSequenceEqual(["1 x 1 ? =  (Unknown item)"], values);
    }

    /// <summary>
    /// A bound item without a recipe is reported as an error
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task GetItemValuesReportsMissingRecipe()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1, 5, "AccountBound");
        data.TradingPostPrices[1] = 7;

        var values = await GetItemValues(data).ConfigureAwait(false);

        Assert.AreSequenceEqual(["1 x 1 Item 1 =  (Missing recipe)"], values);
    }

    /// <summary>
    /// Get the values of item 1 in a compact format
    /// </summary>
    /// <param name="data">Item data</param>
    /// <returns>Formatted item values</returns>
    private static async Task<List<string>> GetItemValues(ItemDataSourceStub data)
    {
        using (var calculator = new GuildWars2ItemValueCalculator(null, data))
        {
            var values = await calculator.GetItemValues(1).ConfigureAwait(false);

            return values.Select(obj => $"{obj.Count} x {obj.Id} {obj.Name} = {obj.Value}{(obj.ErrorMessage == null ? string.Empty : $" ({obj.ErrorMessage})")}")
                         .ToList();
        }
    }

    #endregion // Methods
}