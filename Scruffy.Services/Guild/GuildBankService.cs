using Discord;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Account;
using Scruffy.Data.Entity.Repositories.Guild;
using Scruffy.Data.Json.GuildWars2.Guild;
using Scruffy.Data.Json.GuildWars2.Items;
using Scruffy.Services.Core;
using Scruffy.Services.Core.Localization;
using Scruffy.Services.CoreData;
using Scruffy.Services.Discord;
using Scruffy.Services.WebApi;

namespace Scruffy.Services.Guild;

/// <summary>
/// Guild bank services
/// </summary>
public class GuildBankService : LocatedServiceBase
{
    #region Fields

    /// <summary>
    /// User management service
    /// </summary>
    private readonly UserManagementService _userManagementService;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="localizationService">Localization service</param>
    /// <param name="userManagementService">User management service</param>
    public GuildBankService(LocalizationService localizationService, UserManagementService userManagementService)
        : base(localizationService)
    {
        _userManagementService = userManagementService;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Validation the guild bank
    /// </summary>
    /// <param name="commandContext">Command context</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task Check(InteractionContextContainer commandContext)
    {
        await commandContext.DeferProcessing()
                            .ConfigureAwait(false);

        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            var guild = dbFactory.GetRepository<GuildRepository>()
                                 .GetQuery()
                                 .Where(obj => obj.DiscordServerId == commandContext.Guild.Id)
                                 .Select(obj => new
                                                {
                                                    obj.ApiKey,
                                                    obj.GuildId
                                                })
                                 .FirstOrDefault();

            if (string.IsNullOrWhiteSpace(guild?.ApiKey))
            {
                await commandContext.ReplyAsync(LocalizationGroup.GetText("NoApiKey", "The guild ist not configured."))
                                    .ConfigureAwait(false);

                return;
            }

            var msg = new EmbedBuilder();

            msg.WithTitle(LocalizationGroup.GetText("BankValidation", "Guild bank validation"));
            msg.WithDescription(LocalizationGroup.GetText("BankValidationResult", "In the following message you can see the results of the bank validation."));
            msg.WithFooter("Scruffy", "https://cdn.discordapp.com/app-icons/838381119585648650/823930922cbe1e5a9fa8552ed4b2a392.png?size=64");
            msg.WithTimestamp(DateTime.Now);

            var connector = new GuildWars2ApiConnector(guild.ApiKey);

            await using (connector.ConfigureAwait(false))
            {
                var vault = await connector.GetGuildVault(guild.GuildId)
                                           .ConfigureAwait(false);

                foreach (var stash in vault)
                {
                    var fieldBuilder = new StringBuilder();

                    await AppendDuplicationCheck(fieldBuilder, connector, commandContext.Client, stash).ConfigureAwait(false);

                    AppendCoinsCheck(fieldBuilder, commandContext.Client, stash.Coins);

                    fieldBuilder.Append("\u200B");

                    msg.AddField(stash.Note ?? "Stash", fieldBuilder.ToString());
                }
            }

            await commandContext.ReplyAsync(embed: msg.Build())
                                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Validation the guild bank
    /// </summary>
    /// <param name="commandContext">Command context</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task CheckUnlocksDyes(InteractionContextContainer commandContext)
    {
        await commandContext.DeferProcessing()
                            .ConfigureAwait(false);

        var isFirstReply = true;

        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            var guild = dbFactory.GetRepository<GuildRepository>()
                                 .GetQuery()
                                 .Where(obj => obj.DiscordServerId == commandContext.Guild.Id)
                                 .Select(obj => new
                                                {
                                                    obj.ApiKey,
                                                    obj.GuildId
                                                })
                                 .FirstOrDefault();

            if (string.IsNullOrWhiteSpace(guild?.ApiKey))
            {
                await commandContext.ReplyAsync(LocalizationGroup.GetText("NoApiKey", "The guild ist not configured."))
                                    .ConfigureAwait(false);

                return;
            }

            var user = await _userManagementService.GetUserByDiscordAccountId(commandContext.User)
                                                   .ConfigureAwait(false);

            var apiKeys = dbFactory.GetRepository<AccountRepository>()
                                   .GetQuery()
                                   .Where(obj => obj.UserId == user.Id)
                                   .Select(obj => new
                                                  {
                                                      obj.ApiKey,
                                                      obj.Name
                                                  })
                                   .ToList();

            if (apiKeys.Count == 0)
            {
                await commandContext.ReplyAsync(LocalizationGroup.GetText("NoAccountApiKey", "You don't have any api keys configured."))
                                    .ConfigureAwait(false);

                return;
            }

            var guildConnector = new GuildWars2ApiConnector(guild.ApiKey);

            await using (guildConnector.ConfigureAwait(false))
            {
                var vault = await guildConnector.GetGuildVault(guild.GuildId)
                                                .ConfigureAwait(false);

                var itemIds = vault.SelectMany(obj => obj.Slots)
                                   .Where(obj => obj != null)
                                   .Select(obj => (int?)obj.ItemId)
                                   .Distinct()
                                   .ToList();

                var items = await guildConnector.GetItems(itemIds)
                                                .ConfigureAwait(false);

                foreach (var apiKey in apiKeys)
                {
                    var accountConnector = new GuildWars2ApiConnector(apiKey.ApiKey);

                    await using (accountConnector.ConfigureAwait(false))
                    {
                        var dyes = await accountConnector.GetDyes()
                                                         .ConfigureAwait(false);

                        var builder = CreateDyesEmbed(commandContext.Client, apiKey.Name, items, dyes);

                        if (isFirstReply)
                        {
                            isFirstReply = false;

                            await commandContext.ReplyAsync(embed: builder.Build())
                                                .ConfigureAwait(false);
                        }
                        else
                        {
                            await commandContext.SendMessageAsync(embed: builder.Build())
                                                .ConfigureAwait(false);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Append the check for items which occupy more slots than necessary
    /// </summary>
    /// <param name="stringBuilder">String builder</param>
    /// <param name="connector">Guild Wars 2 API connector</param>
    /// <param name="client">Discord client</param>
    /// <param name="stash">Stash</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AppendDuplicationCheck(StringBuilder stringBuilder, GuildWars2ApiConnector connector, IDiscordClient client, GuildStash stash)
    {
        foreach (var (itemId, positions) in GuildStashEvaluator.GetDuplicates(stash.Slots))
        {
            var item = await connector.GetItem(itemId)
                                      .ConfigureAwait(false);

            stringBuilder.AppendLine(item.Name);

            foreach (var (column, row) in positions)
            {
                stringBuilder.AppendLine($"- {Format.Code($"({column}/{row})")}");
            }
        }

        if (stringBuilder.Length > 0)
        {
            stringBuilder.Insert(0,
                                 $"{Format.Bold(LocalizationGroup.GetText("DuplicationCheck", "Duplication check"))} \u200B {DiscordEmoteService.GetCrossEmote(client)}\n");
        }
        else
        {
            stringBuilder.AppendLine($"{Format.Bold(LocalizationGroup.GetText("DuplicationCheck", "Duplication check"))} \u200B {DiscordEmoteService.GetCheckEmote(client)}");
        }
    }

    /// <summary>
    /// Append the check for coins which don't add up to full gold coins
    /// </summary>
    /// <param name="stringBuilder">String builder</param>
    /// <param name="client">Discord client</param>
    /// <param name="coins">Coins</param>
    private void AppendCoinsCheck(StringBuilder stringBuilder, IDiscordClient client, int coins)
    {
        if (coins != 0 && coins % 10000 != 0)
        {
            var goldCoins = coins / 10000;
            var silverCoins = (coins - (goldCoins * 10000)) / 100;
            var copperCoins = coins % 100;

            stringBuilder.AppendLine($"{Format.Bold(LocalizationGroup.GetText("CoinCheck", "Coins check"))} \u200B {DiscordEmoteService.GetCrossEmote(client)}");
            stringBuilder.AppendLine($"{goldCoins} {DiscordEmoteService.GetGuildWars2GoldEmote(client)} {silverCoins} {DiscordEmoteService.GetGuildWars2SilverEmote(client)} {copperCoins} {DiscordEmoteService.GetGuildWars2CopperEmote(client)}");
        }
        else
        {
            stringBuilder.AppendLine($"{Format.Bold(LocalizationGroup.GetText("CoinCheck", "Coins check"))} \u200B {DiscordEmoteService.GetCheckEmote(client)}");
        }
    }

    /// <summary>
    /// Create the embed with the unlocked dyes of an account
    /// </summary>
    /// <param name="client">Discord client</param>
    /// <param name="accountName">Name of the account</param>
    /// <param name="items">Items of the guild bank</param>
    /// <param name="dyes">Ids of the unlocked dyes</param>
    /// <returns>Embed builder</returns>
    private EmbedBuilder CreateDyesEmbed(IDiscordClient client, string accountName, List<Item> items, List<int> dyes)
    {
        var builder = new EmbedBuilder().WithTitle(LocalizationGroup.GetFormattedText("DyeUnlocksTitle", "Dye unlocks {0}", accountName))
                                        .WithColor(Color.Green)
                                        .WithFooter("Scruffy", "https://cdn.discordapp.com/app-icons/838381119585648650/823930922cbe1e5a9fa8552ed4b2a392.png?size=64")
                                        .WithTimestamp(DateTime.Now);

        var fieldBuilder = new StringBuilder();
        var fieldCounter = 1;

        foreach (var item in items.Where(obj => obj.Type == "Consumable"
                                                && obj.Details?.Type == "Unlock"
                                                && obj.Details?.UnlockType == "Dye")
                                  .OrderBy(obj => obj.Name))
        {
            var currentLine = dyes.Contains(item.Details.ColorId ?? 0)
                                  ? $"{DiscordEmoteService.GetCheckEmote(client)} {item.Name}"
                                  : $"{DiscordEmoteService.GetCrossEmote(client)} {item.Name}";

            if (fieldBuilder.Length + currentLine.Length > 1000)
            {
                builder.AddField(LocalizationGroup.GetFormattedText("DyesFields", "Dyes #{0}", fieldCounter), fieldBuilder.ToString(), true);

                fieldBuilder = new StringBuilder();
                fieldCounter++;
            }

            fieldBuilder.AppendLine(currentLine);
        }

        if (fieldBuilder.Length == 0)
        {
            fieldBuilder.Append("\u200b");
        }

        builder.AddField(LocalizationGroup.GetFormattedText("DyesFields", "Dyes #{0}", fieldCounter), fieldBuilder.ToString(), true);

        return builder;
    }

    #endregion // Methods
}