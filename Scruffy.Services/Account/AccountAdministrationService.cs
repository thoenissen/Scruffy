using Discord;

using Scruffy.Data.Converter;
using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.GuildWars2.Account;
using Scruffy.Data.Entity.Repositories.GuildWars2.Guild;
using Scruffy.Data.Enumerations.GuildWars2;
using Scruffy.Data.Json.GuildWars2.Core;
using Scruffy.Services.Core;
using Scruffy.Services.Core.Exceptions.WebApi;
using Scruffy.Services.Core.Localization;
using Scruffy.Services.Discord;
using Scruffy.Services.WebApi;

namespace Scruffy.Services.Account;

/// <summary>
/// Account administration
/// </summary>
public class AccountAdministrationService : LocatedServiceBase
{
    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="localizationService">Localization service</param>
    public AccountAdministrationService(LocalizationService localizationService)
        : base(localizationService)
    {
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Editing a existing account
    /// </summary>
    /// <param name="context">Command context</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task Validate(InteractionContextContainer context)
    {
        await context.DeferProcessing()
                     .ConfigureAwait(false);

        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            var result = new AccountValidationResult();

            var accounts = dbFactory.GetRepository<GuildWarsAccountRepository>()
                                    .GetQuery()
                                    .Select(obj => new
                                                   {
                                                       obj.Name,
                                                       obj.ApiKey,
                                                       obj.Permissions
                                                   })
                                    .ToList();

            foreach (var account in accounts)
            {
                await ValidateAccount(dbFactory, account.Name, account.ApiKey, account.Permissions, result).ConfigureAwait(false);
            }

            await PostValidationResult(context, result).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Checking unknown users of the given guild
    /// </summary>
    /// <param name="context">Command context</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task CheckUnknownUsers(InteractionContextContainer context)
    {
        await context.DeferAsync()
                     .ConfigureAwait(false);

        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            var today = DateTime.Today;

            var guildWarsAccounts = dbFactory.GetRepository<GuildWarsAccountRepository>()
                                             .GetQuery()
                                             .Select(obj => obj);

            var unknownUsers = dbFactory.GetRepository<GuildWarsGuildHistoricMemberRepository>()
                                        .GetQuery()
                                        .Where(obj => obj.Date == today
                                                      && obj.Guild.DiscordServerId == context.Guild.Id
                                                      && guildWarsAccounts.Any(obj2 => obj2.Name == obj.Name) == false)
                                        .Select(obj => new
                                                       {
                                                           obj.Name,
                                                           obj.JoinedAt
                                                       })
                                        .OrderBy(obj => obj.JoinedAt)
                                        .ToList();

            if (unknownUsers.Count > 0)
            {
                var embedBuilder = new EmbedBuilder().WithTitle(LocalizationGroup.GetText("UnknownUsers", "Unknown users"))
                                                     .WithFooter("Scruffy", "https://cdn.discordapp.com/app-icons/838381119585648650/823930922cbe1e5a9fa8552ed4b2a392.png?size=64")
                                                     .WithColor(Color.Green)
                                                     .WithTimestamp(DateTime.Now);

                var stringBuilder = new StringBuilder();

                foreach (var user in unknownUsers)
                {
                    stringBuilder.Append(Format.Bold(user.Name));
                    stringBuilder.Append(" (");
                    stringBuilder.Append(user.JoinedAt?.ToString("g", LocalizationGroup.CultureInfo));
                    stringBuilder.Append(" | ");

                    var days = (DateTime.Now - user.JoinedAt)?.TotalDays.ToString("0");

                    stringBuilder.Append(days);
                    stringBuilder.Append(" ");

                    if (days == "1")
                    {
                        stringBuilder.Append(LocalizationGroup.GetText("Day", "Day"));
                    }
                    else
                    {
                        stringBuilder.Append(LocalizationGroup.GetText("Days", "Days"));
                    }

                    stringBuilder.Append(")");
                    stringBuilder.Append(Environment.NewLine);
                }

                embedBuilder.WithDescription(stringBuilder.ToString());

                await context.ReplyAsync(embed: embedBuilder.Build())
                             .ConfigureAwait(false);
            }
            else
            {
                await context.ReplyAsync(LocalizationGroup.GetText("NoUnknownUsers", "There are no unknown users in the guild."))
                             .ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Checks if the token has the permissions which are required to validate an account
    /// </summary>
    /// <param name="tokenInformation">Token information</param>
    /// <returns>Are all required permissions available?</returns>
    private static bool HasRequiredPermissions(TokenInformation tokenInformation)
    {
        return tokenInformation?.Permissions != null
               && tokenInformation.Permissions.Contains(TokenInformation.Permission.Account)
               && tokenInformation.Permissions.Contains(TokenInformation.Permission.Characters)
               && tokenInformation.Permissions.Contains(TokenInformation.Permission.Progression);
    }

    /// <summary>
    /// Posts a list of accounts as a code block
    /// </summary>
    /// <param name="context">Command context</param>
    /// <param name="title">Title of the list</param>
    /// <param name="lines">Lines of the list</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task PostAccountList(InteractionContextContainer context, string title, IEnumerable<string> lines)
    {
        var sb = new StringBuilder();

        sb.AppendLine(title);
        sb.Append("```");

        foreach (var line in lines)
        {
            sb.AppendLine(line);
        }

        sb.Append("```");

        await context.SendMessageAsync(sb.ToString())
                     .ConfigureAwait(false);
    }

    /// <summary>
    /// Validates a single account and refreshes its stored permissions
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="name">Name of the account</param>
    /// <param name="apiKey">API key of the account</param>
    /// <param name="storedPermissions">Stored permissions of the account</param>
    /// <param name="result">Result to which the problems of the account are added</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ValidateAccount(RepositoryFactory dbFactory, string name, string apiKey, GuildWars2ApiPermission storedPermissions, AccountValidationResult result)
    {
        var connector = new GuildWars2ApiConnector(apiKey);

        await using (connector.ConfigureAwait(false))
        {
            try
            {
                var tokenInformation = await connector.GetTokenInformationAsync()
                                                      .ConfigureAwait(false);

                var permissions = GuildWars2ApiDataConverter.ToPermission(tokenInformation?.Permissions);

                if (HasRequiredPermissions(tokenInformation))
                {
                    var accountInformation = await connector.GetAccountInformationAsync()
                                                            .ConfigureAwait(false);

                    if (accountInformation.Name != name)
                    {
                        result.InvalidNames.Add((name, accountInformation.Name));
                    }
                }
                else
                {
                    result.InvalidPermissions.Add((name, permissions));
                }

                if (storedPermissions != permissions)
                {
                    dbFactory.GetRepository<GuildWarsAccountRepository>()
                             .Refresh(obj => obj.Name == name,
                                      obj => obj.Permissions = permissions);
                }
            }
            catch (MissingGuildWars2ApiPermissionException)
            {
                result.InvalidPermissions.Add((name, GuildWars2ApiPermission.None));
            }
            catch (Exception ex)
            {
                result.UnknownErrors.Add((name, ex.Message));
            }
        }
    }

    /// <summary>
    /// Posts the result of the account validation
    /// </summary>
    /// <param name="context">Command context</param>
    /// <param name="result">Result</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task PostValidationResult(InteractionContextContainer context, AccountValidationResult result)
    {
        if (result.HasProblems == false)
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoInvalidAccounts", "There are no invalid accounts."))
                         .ConfigureAwait(false);

            return;
        }

        if (result.InvalidPermissions.Count > 0)
        {
            await PostAccountList(context,
                                  LocalizationGroup.GetText("ListOfInvalidAccountsPermissions", "The following accounts are invalid or have missing permissions:"),
                                  result.InvalidPermissions.Select(obj => $"{obj.Name} ({obj.Permissions})")).ConfigureAwait(false);
        }

        if (result.InvalidNames.Count > 0)
        {
            await PostAccountList(context,
                                  LocalizationGroup.GetText("ListOfInvalidAccountsNewNames", "The following accounts are renamed"),
                                  result.InvalidNames.Select(obj => $"{obj.Name} -> {obj.NewName}")).ConfigureAwait(false);
        }

        if (result.UnknownErrors.Count > 0)
        {
            await PostAccountList(context,
                                  LocalizationGroup.GetText("ListOfUnknownErrors", "The following accounts could not be checked"),
                                  result.UnknownErrors.Select(obj => $"{obj.Name} ({obj.Exception})")).ConfigureAwait(false);
        }
    }

    #endregion // Methods
}