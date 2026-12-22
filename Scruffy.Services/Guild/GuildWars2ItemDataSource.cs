using Microsoft.EntityFrameworkCore;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.GuildWars2.GameData;
using Scruffy.Data.Entity.Tables.GuildWars2.GameData;
using Scruffy.Data.Json.GuildWars2.Items;
using Scruffy.Data.Json.GuildWars2.TradingPost;
using Scruffy.Data.Services.Guild;
using Scruffy.Services.WebApi;

namespace Scruffy.Services.Guild;

/// <summary>
/// Loads the item data from the database and the Guild Wars 2 API and keeps it in memory
/// </summary>
public class GuildWars2ItemDataSource : IGuildWars2ItemDataSource
{
    #region Fields

    /// <summary>
    /// Repository factory
    /// </summary>
    private readonly RepositoryFactory _dbFactory;

    /// <summary>
    /// Connector
    /// </summary>
    private readonly GuildWars2ApiConnector _connector;

    /// <summary>
    /// Conversions of guild upgrades to items
    /// </summary>
    private readonly Dictionary<int, int?> _conversions = [];

    /// <summary>
    /// Items
    /// </summary>
    private Dictionary<int, Item> _items = [];

    /// <summary>
    /// Trading post prices
    /// </summary>
    private Dictionary<int, TradingPostItemPrice> _tradingPostPrices = [];

    /// <summary>
    /// Recipes
    /// </summary>
    private Dictionary<int, ItemRecipe> _recipes = [];

    /// <summary>
    /// Are all custom recipes already part of <see cref="_recipes"/>?
    /// </summary>
    private bool _isCustomRecipesLoaded;

    /// <summary>
    /// Custom values
    /// </summary>
    private List<CustomValueData> _customValues;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="connector">Connector, which is not disposed by this object</param>
    public GuildWars2ItemDataSource(RepositoryFactory dbFactory, GuildWars2ApiConnector connector)
    {
        _dbFactory = dbFactory;
        _connector = connector;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Load all custom values and recipes and the data of the given items at once
    /// </summary>
    /// <param name="itemIds">Item IDs</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task Preload(List<int?> itemIds)
    {
        _customValues = await LoadCustomValues().ConfigureAwait(false);

        var customRecipes = await _dbFactory.GetRepository<GuildWarsCustomRecipeEntryRepository>()
                                            .GetQuery()
                                            .Select(obj => obj)
                                            .ToListAsync()
                                            .ConfigureAwait(false);

        _tradingPostPrices = (await _connector.GetTradingPostPrices(itemIds).ConfigureAwait(false)).ToDictionary(obj => obj.Id, obj => obj);
        _items = (await _connector.GetItems(itemIds).ConfigureAwait(false)).ToDictionary(obj => obj.Id, obj => obj);

        _recipes = customRecipes.GroupBy(obj => obj.ItemId)
                                .ToDictionary(obj => obj.Key, CreateCustomRecipe);
        _isCustomRecipesLoaded = true;
    }

    /// <summary>
    /// Create a recipe from its custom entries
    /// </summary>
    /// <param name="entries">Entries of the recipe</param>
    /// <returns>Recipe</returns>
    private static ItemRecipe CreateCustomRecipe(IEnumerable<GuildWarsCustomRecipeEntryEntity> entries)
    {
        return new ItemRecipe
               {
                   Ingredients = entries.Select(obj => new ItemIngredient
                                                       {
                                                           ItemId = obj.IngredientItemId,
                                                           Count = obj.IngredientCount
                                                       })
                                        .ToList(),
                   OutputItemCount = 1
               };
    }

    /// <summary>
    /// Load all custom values
    /// </summary>
    /// <returns>Custom values</returns>
    private Task<List<CustomValueData>> LoadCustomValues()
    {
        return _dbFactory.GetRepository<GuildWarsItemRepository>()
                         .GetQuery()
                         .Where(obj => obj.CustomValue != null)
                         .Select(obj => new CustomValueData
                                        {
                                            ItemId = obj.ItemId,
                                            Value = obj.CustomValue.Value,
                                            IsCustomValueThresholdActivated = obj.IsCustomValueThresholdActivated
                                        })
                         .ToListAsync();
    }

    /// <summary>
    /// Load an item which is only known in the database
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <returns>Item or <see langword="null"/> if it is unknown</returns>
    private Item LoadItemFromDatabase(int itemId)
    {
        var itemEntity = _dbFactory.GetRepository<GuildWarsItemRepository>()
                                   .GetQuery()
                                   .FirstOrDefault(obj => obj.ItemId == itemId);

        return itemEntity == null
                   ? null
                   : new Item
                     {
                         Id = itemId,
                         VendorValue = itemEntity.VendorValue
                     };
    }

    /// <summary>
    /// Load the custom recipe of an item
    /// </summary>
    /// <param name="itemId">Item ID</param>
    /// <returns>Recipe or <see langword="null"/> if there is none</returns>
    private async Task<ItemRecipe> LoadCustomRecipe(int itemId)
    {
        var entries = await _dbFactory.GetRepository<GuildWarsCustomRecipeEntryRepository>()
                                      .GetQuery()
                                      .Where(obj => obj.ItemId == itemId)
                                      .ToListAsync()
                                      .ConfigureAwait(false);

        return entries.Count > 0
                   ? CreateCustomRecipe(entries)
                   : null;
    }

    #endregion // Methods

    #region IGuildWars2ItemDataSource

    /// <inheritdoc/>
    public async Task<CustomValueData> GetCustomValue(int itemId)
    {
        _customValues ??= await LoadCustomValues().ConfigureAwait(false);

        return _customValues.FirstOrDefault(obj => obj.ItemId == itemId);
    }

    /// <inheritdoc/>
    public async Task<Item> GetItem(int itemId)
    {
        if (_items.TryGetValue(itemId, out var item) == false)
        {
            item = await _connector.GetItem(itemId).ConfigureAwait(false)
                       ?? LoadItemFromDatabase(itemId);

            _items[itemId] = item;
        }

        return item;
    }

    /// <inheritdoc/>
    public async Task<TradingPostItemPrice> GetTradingPostPrice(int itemId)
    {
        if (_tradingPostPrices.TryGetValue(itemId, out var price) == false)
        {
            var prices = await _connector.GetTradingPostPrices([itemId])
                                         .ConfigureAwait(false);

            price = _tradingPostPrices[itemId] = prices.FirstOrDefault();
        }

        return price;
    }

    /// <inheritdoc/>
    public async Task<ItemRecipe> GetRecipe(int itemId)
    {
        if (_recipes.TryGetValue(itemId, out var recipe) == false)
        {
            if (_isCustomRecipesLoaded == false)
            {
                recipe = await LoadCustomRecipe(itemId).ConfigureAwait(false);
            }

            recipe ??= await _connector.GetRecipe(itemId)
                                       .ConfigureAwait(false);

            _recipes[itemId] = recipe;
        }

        return recipe;
    }

    /// <inheritdoc/>
    public int? GetUpgradeItemId(int upgradeId)
    {
        if (_conversions.TryGetValue(upgradeId, out var itemId) == false)
        {
            itemId = _conversions[upgradeId] = _dbFactory.GetRepository<GuildWarsItemGuildUpgradeConversionRepository>()
                                                         .GetQuery()
                                                         .Where(obj => obj.UpgradeId == upgradeId)
                                                         .Select(obj => (int?)obj.ItemId)
                                                         .FirstOrDefault();
        }

        return itemId;
    }

    #endregion // IGuildWars2ItemDataSource
}