using Discord;

using Scruffy.Data.Converter;
using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Account;
using Scruffy.Data.Entity.Repositories.Guild;
using Scruffy.Data.Entity.Tables.Guild;
using Scruffy.Data.Enumerations.GuildWars2;
using Scruffy.Services.Discord.Interfaces;
using Scruffy.Services.WebApi;

namespace Scruffy.Services.Debug;

/// <summary>
/// Debug service
/// </summary>
public class DebugService
{
    #region Methods

    /// <summary>
    /// List roles
    /// </summary>
    /// <param name="commandContext">Context</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task ListRoles(IContextContainer commandContext)
    {
        await ListEntries(commandContext, "Roles", commandContext.Guild.Roles.Select(obj => obj.Mention).OrderBy(obj => obj)).ConfigureAwait(false);
    }

    /// <summary>
    /// List channels
    /// </summary>
    /// <param name="commandContext">Context</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task ListChannels(IContextContainer commandContext)
    {
        var channels = await commandContext.Guild
                                           .GetChannelsAsync()
                                           .ConfigureAwait(false);

        await ListEntries(commandContext, "Channels", channels.Select(obj => MentionUtils.MentionChannel(obj.Id)).OrderBy(obj => obj)).ConfigureAwait(false);
    }

    /// <summary>
    /// List emojis
    /// </summary>
    /// <param name="commandContext">Context</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task ListEmojis(IContextContainer commandContext)
    {
        await ListEntries(commandContext, "Emojis", commandContext.Guild.Emotes.Select(obj => obj.ToString()).OrderBy(obj => obj)).ConfigureAwait(false);
    }

    /// <summary>
    /// List emojis
    /// </summary>
    /// <param name="commandContext">Context</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task ListUsers(IContextContainer commandContext)
    {
        var members = await commandContext.Guild
                                          .GetUsersAsync()
                                          .ConfigureAwait(true);

        await ListEntries(commandContext,
                          "Users",
                          members.Select(obj => obj.Mention)
                                 .OrderBy(obj => obj)
                                 .ToList()).ConfigureAwait(false);
    }

    /// <summary>
    /// Posting the number of unprocessed guild log entries, if there are any
    /// </summary>
    /// <param name="channel">Channel</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task PostLogOverview(IMessageChannel channel)
    {
        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            var guildLogEntriesText = GetUnprocessedGuildLogEntriesText(dbFactory);

            if (guildLogEntriesText.Length > 0)
            {
                var builder = new EmbedBuilder().WithTitle("Bot state report")
                                                .WithColor(Color.Green)
                                                .WithFooter("Scruffy", "https://cdn.discordapp.com/app-icons/838381119585648650/823930922cbe1e5a9fa8552ed4b2a392.png?size=64")
                                                .WithTimestamp(DateTime.Now)
                                                .AddField("Unprocessed guild log entries", $"```{Environment.NewLine}{guildLogEntriesText}```");

                await channel.SendMessageAsync(embed: builder.Build())
                             .ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Refresh accounts
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task RefreshAccount()
    {
        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            await dbFactory.GetRepository<AccountRepository>()
                           .RefreshRangeAsync(obj => obj.Permissions == GuildWars2ApiPermission.None,
                                              async obj =>
                                              {
                                                  var connector = new GuildWars2ApiConnector(obj.ApiKey);

                                                  await using (connector.ConfigureAwait(false))
                                                  {
                                                      var tokenInfo = await connector.GetTokenInformationAsync()
                                                                                     .ConfigureAwait(false);

                                                      obj.Permissions = GuildWars2ApiDataConverter.ToPermission(tokenInfo.Permissions);
                                                  }
                                              })
                           .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Get the number of unprocessed guild log entries by type
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <returns>Overview text</returns>
    private static string GetUnprocessedGuildLogEntriesText(RepositoryFactory dbFactory)
    {
        var stringBuilder = new StringBuilder();

        var today = DateTime.Today;

        foreach (var type in dbFactory.GetRepository<GuildLogEntryRepository>()
                                      .GetQuery()
                                      .Where(obj => obj.IsProcessed == false
                                                    && (obj.Type == GuildLogEntryEntity.Types.Stash
                                                        || obj.Type == GuildLogEntryEntity.Types.Upgrade)
                                                    && obj.Time < today)
                                      .GroupBy(obj => obj.Type)
                                      .Select(obj => new
                                                     {
                                                         Type = obj.Key,
                                                         Count = obj.Count()
                                                     }))
        {
            stringBuilder.AppendLine($"{type.Type}: {type.Count}");
        }

        return stringBuilder.ToString();
    }

    /// <summary>
    /// List entries
    /// </summary>
    /// <param name="commandContext">Context</param>
    /// <param name="description">Description</param>
    /// <param name="entries">Entries</param>
    /// <param name="isAddInline">Adding inline code</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ListEntries(IContextContainer commandContext, string description, IEnumerable<string> entries, bool isAddInline = true)
    {
        var embedBuilder = new EmbedBuilder
                           {
                               Color = Color.Green,
                               Description = description
                           };

        var fieldCounter = 1;
        var stringBuilder = new StringBuilder();

        foreach (var entry in entries)
        {
            var currentLine = isAddInline
                                  ? $"{entry} - {Format.Code(entry)}\n"
                                  : $"{entry}\n";

            if (currentLine.Length + stringBuilder.Length > 1024)
            {
                embedBuilder.AddField($"#{fieldCounter}", stringBuilder.ToString());

                if (fieldCounter == 5)
                {
                    fieldCounter = 1;

                    await commandContext.Channel
                                        .SendMessageAsync(embed: embedBuilder.Build())
                                        .ConfigureAwait(false);

                    embedBuilder = new EmbedBuilder
                                   {
                                       Color = Color.Green
                                   };
                }
                else
                {
                    fieldCounter++;
                }

                stringBuilder = new StringBuilder();
            }

            stringBuilder.Append(currentLine);
        }

        embedBuilder.AddField($"#{fieldCounter}", stringBuilder.ToString());

        await commandContext.Channel
                            .SendMessageAsync(embed: embedBuilder.Build())
                            .ConfigureAwait(false);
    }

    #endregion // Methods
}