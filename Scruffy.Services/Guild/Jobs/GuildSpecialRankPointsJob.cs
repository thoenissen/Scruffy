using System.Data;

using Discord;
using Discord.WebSocket;

using Microsoft.Extensions.DependencyInjection;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Discord;
using Scruffy.Data.Entity.Repositories.Guild;
using Scruffy.Data.Enumerations.General;
using Scruffy.Data.Enumerations.Guild;
using Scruffy.Services.Core;
using Scruffy.Services.Core.JobScheduler;
using Scruffy.Services.CoreData;
using Scruffy.Services.Discord;

namespace Scruffy.Services.Guild.Jobs;

/// <summary>
/// Calculating the daily points
/// </summary>
public class GuildSpecialRankPointsJob : LocatedAsyncJob
{
    #region Fields

    /// <summary>
    /// Discord client
    /// </summary>
    private readonly DiscordSocketClient _discordClient;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="discordClient">Discord client</param>
    public GuildSpecialRankPointsJob(DiscordSocketClient discordClient)
    {
        _discordClient = discordClient;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Grant or revoke the roles
    /// </summary>
    /// <param name="configurationId">Id of the special rank configuration</param>
    /// <param name="actions">Role changes</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task ApplyRoleChanges(long configurationId, IReadOnlyCollection<(bool IsGrant, IGuildUser User, ulong RoleId)> actions)
    {
        foreach (var (isGrant, user, roleId) in actions)
        {
            try
            {
                var role = user.Guild.GetRole(roleId);

                if (role != null)
                {
                    if (isGrant)
                    {
                        await user.AddRoleAsync(role)
                                  .ConfigureAwait(false);

                        LoggingService.AddJobLogEntry(LogEntryLevel.Warning, nameof(GuildSpecialRankPointsJob), $"Role granted: configuration {configurationId}; user: {user.Id}; role: {role.Id}");
                    }
                    else
                    {
                        await user.RemoveRoleAsync(role)
                                  .ConfigureAwait(false);

                        LoggingService.AddJobLogEntry(LogEntryLevel.Warning, nameof(GuildSpecialRankPointsJob), $"Role revoked: configuration {configurationId}; user: {user.Id}; role: {role.Id}");
                    }
                }
                else
                {
                    LoggingService.AddJobLogEntry(LogEntryLevel.Error, nameof(GuildSpecialRankPointsJob), "Role assignment", $"Unknown role {roleId} at {user.Guild.Id}", null);
                }
            }
            catch (Exception ex)
            {
                LoggingService.AddJobLogEntry(LogEntryLevel.Error, nameof(GuildSpecialRankPointsJob), "Role assignment", null, ex);
            }
        }
    }

    /// <summary>
    /// Add the points of the current day
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="client">Discord client</param>
    /// <param name="userManagementService">User management service</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AddPoints(RepositoryFactory dbFactory, DiscordSocketClient client, UserManagementService userManagementService)
    {
        foreach (var configuration in dbFactory.GetRepository<GuildSpecialRankConfigurationRepository>()
                                               .GetQuery()
                                               .Where(obj => obj.IsDeleted == false)
                                               .Select(obj => new
                                                              {
                                                                  obj.Id,
                                                                  obj.Guild.DiscordServerId,
                                                                  obj.MaximumPoints,
                                                                  Roles = obj.GuildSpecialRankRoleAssignments
                                                                             .Select(obj2 => new
                                                                                             {
                                                                                                 obj2.DiscordRoleId,
                                                                                                 obj2.Points
                                                                                             }),
                                                                  IgnoreRoles = obj.GuildSpecialRankIgnoreRoleAssignments
                                                                                   .Select(obj2 => obj2.DiscordRoleId)
                                                              })
                                               .ToList())
        {
            var points = new List<(ulong UserId, double Points)>();

            var guild = client.GetGuild(configuration.DiscordServerId);

            await foreach (var users in guild.GetUsersAsync().ConfigureAwait(false))
            {
                foreach (var user in users)
                {
                    if (configuration.IgnoreRoles.Any(obj => user.RoleIds.Any(obj2 => obj2 == obj)) == false)
                    {
                        foreach (var role in configuration.Roles)
                        {
                            if (user.RoleIds.Any(obj => obj == role.DiscordRoleId))
                            {
                                points.Add((user.Id, role.Points));
                            }
                        }
                    }
                }
            }

            var discordUserAccountIds = points.Select(obj => obj.UserId)
                                              .ToList();

            var accounts = dbFactory.GetRepository<DiscordAccountRepository>()
                                    .GetQuery()
                                    .Where(obj => discordUserAccountIds.Contains(obj.Id))
                                    .ToDictionary(obj => obj.Id, obj => obj.UserId);

            foreach (var pointsPerUser in points.GroupBy(obj => obj.UserId))
            {
                var user = await _discordClient.GetUserAsync(pointsPerUser.Key)
                                               .ConfigureAwait(false);

                await userManagementService.CheckDiscordAccountAsync(user)
                                           .ConfigureAwait(false);

                var transaction = dbFactory.BeginTransaction(IsolationLevel.RepeatableRead);

                await using (transaction.ConfigureAwait(false))
                {
                    if (accounts.TryGetValue(pointsPerUser.Key, out var userId))
                    {
                        if (await dbFactory.GetRepository<GuildSpecialRankPointsRepository>()
                                           .AddPoints(configuration.Id, configuration.MaximumPoints, userId, pointsPerUser.Select(obj => obj.Points).ToList())
                                           .ConfigureAwait(false))
                        {
                            await transaction.CommitAsync()
                                             .ConfigureAwait(false);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Refresh the roles according to the current points
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="client">Discord client</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task RefreshRoles(RepositoryFactory dbFactory, DiscordSocketClient client)
    {
        var channels = dbFactory.GetRepository<GuildChannelConfigurationRepository>()
                                .GetQuery()
                                .Select(obj => obj);

        foreach (var configuration in dbFactory.GetRepository<GuildSpecialRankConfigurationRepository>()
                                               .GetQuery()
                                               .Where(obj => obj.IsDeleted == false)
                                               .Select(obj => new
                                                              {
                                                                  obj.Id,
                                                                  obj.Description,
                                                                  obj.Guild.DiscordServerId,
                                                                  obj.DiscordRoleId,
                                                                  ChannelId = channels.Where(obj2 => obj2.GuildId == obj.GuildId
                                                                                                     && obj2.Type == GuildChannelConfigurationType.SpecialRankRankChange)
                                                                                      .Select(obj2 => (ulong?)obj2.DiscordChannelId)
                                                                                      .FirstOrDefault(),
                                                                  Users = obj.GuildSpecialRankPoints
                                                                             .Where(obj2 => obj2.Points > obj.RemoveThreshold)
                                                                             .SelectMany(obj2 => obj2.User
                                                                                                     .DiscordAccounts
                                                                                                     .Select(obj3 => new
                                                                                                                     {
                                                                                                                         obj3.Id,
                                                                                                                         IsGrantRole = obj2.Points > obj.GrantThreshold
                                                                                                                     })),
                                                                  IgnoreRoles = obj.GuildSpecialRankIgnoreRoleAssignments
                                                                                   .Select(obj2 => obj2.DiscordRoleId)
                                                              })
                                               .ToList())
        {
            var actions = new List<(bool IsGrant, IGuildUser User, ulong RoleId)>();

            var guild = client.GetGuild(configuration.DiscordServerId);

            await foreach (var users in guild.GetUsersAsync()
                                             .ConfigureAwait(false))
            {
                foreach (var user in users)
                {
                    if (configuration.IgnoreRoles.Any(obj => user.RoleIds.Any(obj2 => obj2 == obj)) == false)
                    {
                        var isRoleAssigned = user.RoleIds.Any(obj => obj == configuration.DiscordRoleId);

                        if (isRoleAssigned)
                        {
                            if (configuration.Users.Any(obj => obj.Id == user.Id) == false)
                            {
                                actions.Add((false, user, configuration.DiscordRoleId));
                            }
                        }
                        else if (configuration.Users.FirstOrDefault(obj => obj.Id == user.Id)?.IsGrantRole == true)
                        {
                            actions.Add((true, user, configuration.DiscordRoleId));
                        }
                    }
                }
            }

            if (actions.Count > 0)
            {
                await ApplyRoleChanges(configuration.Id, actions).ConfigureAwait(false);

                if (configuration.ChannelId != null)
                {
                    await PostRoleChanges(client, configuration.ChannelId.Value, configuration.Description, guild.GetRole(configuration.DiscordRoleId), actions).ConfigureAwait(false);
                }
                else
                {
                    LoggingService.AddJobLogEntry(LogEntryLevel.Warning, nameof(GuildSpecialRankPointsJob), $"No notification channel for configuration {configuration.Id}");
                }
            }
        }
    }

    /// <summary>
    /// Post the role changes
    /// </summary>
    /// <param name="client">Discord client</param>
    /// <param name="channelId">Id of the channel</param>
    /// <param name="description">Description of the special rank</param>
    /// <param name="role">Role of the special rank</param>
    /// <param name="actions">Role changes</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task PostRoleChanges(DiscordSocketClient client, ulong channelId, string description, SocketRole role, IReadOnlyCollection<(bool IsGrant, IGuildUser User, ulong RoleId)> actions)
    {
        var builder = new EmbedBuilder().WithTitle(LocalizationGroup.GetText("RoleAssignment", "Role assignment"))
                                        .WithDescription($"{description} ({role.Mention})")
                                        .WithFooter("Scruffy", "https://cdn.discordapp.com/app-icons/838381119585648650/823930922cbe1e5a9fa8552ed4b2a392.png?size=64")
                                        .WithColor(Color.Green)
                                        .WithTimestamp(DateTime.Now);

        if (actions.Any(obj => obj.IsGrant == false))
        {
            var stringBuilder = new StringBuilder();

            foreach (var (_, user, _) in actions.Where(obj => obj.IsGrant == false))
            {
                stringBuilder.AppendLine($"{DiscordEmoteService.GetBulletEmote(client)} {user.Mention}");
            }

            builder.AddField(LocalizationGroup.GetText("RemovedRoles", "Removed roles"), stringBuilder.ToString());
        }

        if (actions.Any(obj => obj.IsGrant))
        {
            var stringBuilder = new StringBuilder();

            foreach (var (_, user, _) in actions.Where(obj => obj.IsGrant))
            {
                stringBuilder.AppendLine($"{DiscordEmoteService.GetBulletEmote(client)} {user.Mention}");
            }

            builder.AddField(LocalizationGroup.GetText("GrantedRoles", "Granted roles"), stringBuilder.ToString());
        }

        var channel = await client.GetChannelAsync(channelId)
                                  .ConfigureAwait(false);

        if (channel is IMessageChannel messageChannel)
        {
            await messageChannel.SendMessageAsync(embed: builder.Build())
                                .ConfigureAwait(false);
        }
    }

    #endregion // Methods

    #region LocatedAsyncJob

    /// <inheritdoc/>
    public override async Task ExecuteOverrideAsync()
    {
        var serviceProvider = ServiceProviderContainer.Current.GetServiceProvider();

        await using (serviceProvider.ConfigureAwait(false))
        {
            var client = serviceProvider.GetService<DiscordSocketClient>();
            var userManagementService = serviceProvider.GetService<UserManagementService>();

            using (var dbFactory = RepositoryFactory.CreateInstance())
            {
                await AddPoints(dbFactory, client, userManagementService).ConfigureAwait(false);
                await RefreshRoles(dbFactory, client).ConfigureAwait(false);
            }
        }
    }

    #endregion // LocatedAsyncJob
}