using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.Guild;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="GuildDonationItemValueCalculator"/>
/// </summary>
[TestClass]
public class GuildDonationItemValueCalculatorTests
{
    #region Methods

    /// <summary>
    /// A custom value takes precedence over everything else and defines the threshold relevance
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task CustomValueTakesPrecedence()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1, 5);
        data.TradingPostPrices[1] = 7;
        data.AddCustomValue(1, 100, true);

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.AreEqual((100L, true), value);
        Assert.IsEmpty(data.RequestedItems);
    }

    /// <summary>
    /// The trading post price is used before the vendor value
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task TradingPostPriceIsUsedBeforeVendorValue()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1, 5);
        data.TradingPostPrices[1] = 7;

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.AreEqual((7L, false), value);
    }

    /// <summary>
    /// Without a price above zero, the vendor value is used
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task VendorValueIsUsedWithoutTradingPostPrice()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1, 5);
        data.TradingPostPrices[1] = 0;

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.AreEqual((5L, false), value);
    }

    /// <summary>
    /// Bound items are not sellable and are valued by their recipe
    /// </summary>
    /// <param name="flag">Flag of the item</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    [DataRow("SoulbindOnAcquire")]
    [DataRow("AccountBound")]
    public async Task PricesOfBoundItemsAreIgnored(string flag)
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1, 5, flag);
        data.TradingPostPrices[1] = 7;
        data.AddItem(2, 10);
        data.AddRecipe(1, 1, [(2, 2)]);

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.AreEqual((20L, false), value);
    }

    /// <summary>
    /// The value of an account bound item is the value of its ingredients per crafted item
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task AccountBoundItemIsCalculatedFromRecipe()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1, 20, "AccountBound");
        data.TradingPostPrices[1] = 500;
        data.AddItem(2, 0);
        data.TradingPostPrices[2] = 30;
        data.AddRecipe(1, 2, [(2, 4)]);

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.AreEqual((60L, false), value);
    }

    /// <summary>
    /// Without any price, the value is the sum of the ingredients
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task UnsellableItemIsCalculatedFromRecipe()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1, 0);
        data.AddItem(2, 10);
        data.AddItem(3, 4);
        data.AddRecipe(1, 1, [(2, 2), (3, 3)]);

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.AreEqual((32L, false), value);
    }

    /// <summary>
    /// The value of the ingredients is divided by the number of created items and rounded down
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task ValueIsDividedByOutputCountWithoutRemainder()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1);
        data.AddItem(2, 10);
        data.AddRecipe(1, 3, [(2, 1)]);

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.AreEqual((3L, false), value);
    }

    /// <summary>
    /// Guild upgrades are valued by the item they correspond to
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task GuildIngredientsAreIncluded()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1);
        data.AddItem(2, 10);
        data.AddItem(3, 7);
        data.UpgradeItems[30] = 3;
        data.AddRecipe(1, 1, [(2, 1)], [(30, 2)]);

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.AreEqual((24L, false), value);
    }

    /// <summary>
    /// A guild upgrade without a corresponding item makes the value unknown
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task MissingUpgradeConversionHasNoValue()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1);
        data.AddItem(2, 10);
        data.AddRecipe(1, 1, [(2, 1)], [(30, 2)]);

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.IsNull(value);
    }

    /// <summary>
    /// An ingredient without a value makes the value unknown and skips the other ingredients, but not the guild upgrades
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task CalculationStopsAtFirstUnknownIngredient()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1);
        data.AddItem(3, 10);
        data.AddItem(4, 10);
        data.UpgradeItems[40] = 4;
        data.AddRecipe(1, 1, [(2, 1), (3, 1)], [(40, 1)]);

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.IsNull(value);
        Assert.AreSequenceEqual([1, 2, 4], data.RequestedItems);
    }

    /// <summary>
    /// An unknown item has no value
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task UnknownItemHasNoValue()
    {
        var data = new ItemDataSourceStub();

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.IsNull(value);
    }

    /// <summary>
    /// An item without a price and a recipe has no value
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task ItemWithoutRecipeHasNoValue()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1);

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.IsNull(value);
    }

    /// <summary>
    /// A recipe without ingredients is worth nothing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task EmptyRecipeIsWorthNothing()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1);
        data.AddRecipe(1, 1, null);

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.AreEqual((0L, false), value);
    }

    /// <summary>
    /// A calculated value is not relevant for the threshold, even if the value of an ingredient is
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task ThresholdRelevanceOfIngredientsIsLost()
    {
        var data = new ItemDataSourceStub();

        data.AddItem(1);
        data.AddCustomValue(2, 100, true);
        data.AddRecipe(1, 1, [(2, 2)]);

        var value = await new GuildDonationItemValueCalculator(data).GetValue(1).ConfigureAwait(false);

        Assert.AreEqual((200L, false), value);
    }

    #endregion // Methods
}