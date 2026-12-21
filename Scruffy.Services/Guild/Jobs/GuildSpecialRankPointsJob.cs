using System.Data;

using Discord;
using Discord.WebSocket;

using Microsoft.Extensions.DependencyInjection;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Discord;
using Scruffy.Data.Entity.Repositories.Guild;
using Scruffy.Data.Enumerations.General;
using Scruffy.Data.Enumerations.Guild;
using Scruffy.Data.Services.Guild;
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

    #region Static methods

    /// <summary>
    /// Get the configurations of the points of all special ranks
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <returns>Configurations</returns>
    private static List<GuildSpecialRankPointsConfigurationData> GetPointsConfigurations(RepositoryFactory dbFactory)
    {
        return dbFactory.GetRepository<GuildSpecialRankConfigurationRepository>()
                        .GetQuery()
                        .Where(obj => obj.IsDeleted == false)
                        .Select(obj => new GuildSpecialRankPointsConfigurationData
                                       {
                                           Id = obj.Id,
                                           DiscordServerId = obj.Guild.DiscordServerId,
                                           MaximumPoints = obj.MaximumPoints,
                                           Roles = obj.GuildSpecialRankRoleAssignments
                                                      .Select(obj2 => new GuildSpecialRankRolePointsData
                                                                      {
                                                                          DiscordRoleId = obj2.DiscordRoleId,
                                                                          Points = obj2.Points
                                                                      }),
                                           IgnoreRoles = obj.GuildSpecialRankIgnoreRoleAssignments
                                                            .Select(obj2 => obj2.DiscordRoleId)
                                       })
                        .ToList();
    }

    /// <summary>
    /// Get the configurations of the roles of all special ranks
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <returns>Configurations</returns>
    private static List<GuildSpecialRankRoleConfigurationData> GetRoleConfigurations(RepositoryFactory dbFactory)
    {
        var channels = dbFactory.GetRepository<GuildChannelConfigurationRepository>()
                                .GetQuery()
                                .Select(obj => obj);

        return dbFactory.GetRepository<GuildSpecialRankConfigurationRepository>()
                        .GetQuery()
                        .Where(obj => obj.IsDeleted == false)
                        .Select(obj => new GuildSpecialRankRoleConfigurationData
                                       {
                                           Id = obj.Id,
                                           Description = obj.Description,
                                           DiscordServerId = obj.Guild.DiscordServerId,
                                           DiscordRoleId = obj.DiscordRoleId,
                                           ChannelId = channels.Where(obj2 => obj2.GuildId == obj.GuildId
                                                                              && obj2.Type == GuildChannelConfigurationType.SpecialRankRankChange)
                                                               .Select(obj2 => (ulong?)obj2.DiscordChannelId)
                                                               .FirstOrDefault(),
                                           Users = obj.GuildSpecialRankPoints
                                                      .Where(obj2 => obj2.Points > obj.RemoveThreshold)
                                                      .SelectMany(obj2 => obj2.User
                                                                              .DiscordAccounts
                                                                              .Select(obj3 => new GuildSpecialRankUserData
                                                                                              {
                                                                                                  Id = obj3.Id,
                                                                                                  IsGrantRole = obj2.Points > obj.GrantThreshold
                                                                                              })),
                                           IgnoreRoles = obj.GuildSpecialRankIgnoreRoleAssignments
                                                            .Select(obj2 => obj2.DiscordRoleId)
                                       })
                        .ToList();
    }

    /// <summary>
    /// Determine the points of all members of a server
    /// </summary>
    /// <param name="client">Discord client</param>
    /// <param name="configuration">Configuration</param>
    /// <returns>Points per user and role</returns>
    private static async Task<List<(ulong UserId, double Points)>> GetPoints(DiscordSocketClient client, GuildSpecialRankPointsConfigurationData configuration)
    {
        var points = new List<(ulong UserId, double Points)>();

        await foreach (var users in client.GetGuild(configuration.DiscordServerId)
                                          .GetUsersAsync()
                                          .ConfigureAwait(false))
        {
            foreach (var user in users)
            {
                points.AddRange(GuildSpecialRankEvaluator.GetRolePoints(configuration, user.RoleIds)
                                                         .Select(obj => (user.Id, obj)));
            }
        }

        return points;
    }

    /// <summary>
    /// Determine the required changes of the role of a special rank
    /// </summary>
    /// <param name="guild">Server</param>
    /// <param name="configuration">Configuration</param>
    /// <returns>Users whose role has to be granted or revoked</returns>
    private static async Task<List<(bool IsGrant, IGuildUser User)>> GetRoleChanges(SocketGuild guild, GuildSpecialRankRoleConfigurationData configuration)
    {
        var changes = new List<(bool IsGrant, IGuildUser User)>();

        await foreach (var users in guild.GetUsersAsync()
                                         .ConfigureAwait(false))
        {
            foreach (var user in users)
            {
                var isGrant = GuildSpecialRankEvaluator.IsRoleToBeGranted(configuration, user.Id, user.RoleIds);

                if (isGrant != null)
                {
                    changes.Add((isGrant.Value, user));
                }
            }
        }

        return changes;
    }

    /// <summary>
    /// Grant or revoke the role of a special rank
    /// </summary>
    /// <param name="configuration">Configuration</param>
    /// <param name="user">User</param>
    /// <param name="isGrant">Has the role to be granted?</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task ChangeRole(GuildSpecialRankRoleConfigurationData configuration, IGuildUser user, bool isGrant)
    {
        try
        {
            var role = user.Guild.GetRole(configuration.DiscordRoleId);

            if (role == null)
            {
                LoggingService.AddJobLogEntry(LogEntryLevel.Error, nameof(GuildSpecialRankPointsJob), "Role assignment", $"Unknown role {configuration.DiscordRoleId} at {user.Guild.Id}", null);
            }
            else if (isGrant)
            {
                await user.AddRoleAsync(role)
                          .ConfigureAwait(false);

                LoggingService.AddJobLogEntry(LogEntryLevel.Warning, nameof(GuildSpecialRankPointsJob), $"Role granted: configuration {configuration.Id}; user: {user.Id}; role: {role.Id}");
            }
            else
            {
                await user.RemoveRoleAsync(role)
                          .ConfigureAwait(false);

                LoggingService.AddJobLogEntry(LogEntryLevel.Warning, nameof(GuildSpecialRankPointsJob), $"Role revoked: configuration {configuration.Id}; user: {user.Id}; role: {role.Id}");
            }
        }
        catch (Exception ex)
        {
            LoggingService.AddJobLogEntry(LogEntryLevel.Error, nameof(GuildSpecialRankPointsJob), "Role assignment", null, ex);
        }
    }

    /// <summary>
    /// Add a field with a list of users, if there are any
    /// </summary>
    /// <param name="builder">Embed builder</param>
    /// <param name="client">Discord client</param>
    /// <param name="title">Title</param>
    /// <param name="users">Users</param>
    private static void AddUsersField(EmbedBuilder builder, DiscordSocketClient client, string title, List<IGuildUser> users)
    {
        if (users.Count == 0)
        {
            return;
        }

        var stringBuilder = new StringBuilder();

        foreach (var user in users)
        {
            stringBuilder.AppendLine($"{DiscordEmoteService.GetBulletEmote(client)} {user.Mention}");
        }

        builder.AddField(title, stringBuilder.ToString());
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Add the points of a special rank to all members
    /// </summary>
    /// <param name="client">Discord client</param>
    /// <param name="userManagementService">User management service</param>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="configuration">Configuration</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AddPoints(DiscordSocketClient client, UserManagementService userManagementService, RepositoryFactory dbFactory, GuildSpecialRankPointsConfigurationData configuration)
    {
        var points = await GetPoints(client, configuration).ConfigureAwait(false);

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

    /// <summary>
    /// Grant and revoke the role of a special rank
    /// </summary>
    /// <param name="client">Discord client</param>
    /// <param name="configuration">Configuration</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task RefreshRoles(DiscordSocketClient client, GuildSpecialRankRoleConfigurationData configuration)
    {
        var guild = client.GetGuild(configuration.DiscordServerId);

        var changes = await GetRoleChanges(guild, configuration).ConfigureAwait(false);

        if (changes.Count == 0)
        {
            return;
        }

        foreach (var (isGrant, user) in changes)
        {
            await ChangeRole(configuration, user, isGrant).ConfigureAwait(false);
        }

        if (configuration.ChannelId == null)
        {
            LoggingService.AddJobLogEntry(LogEntryLevel.Warning, nameof(GuildSpecialRankPointsJob), $"No notification channel for configuration {configuration.Id}");

            return;
        }

        await SendNotification(client, guild, configuration, changes).ConfigureAwait(false);
    }

    /// <summary>
    /// Send a notification about the changed roles
    /// </summary>
    /// <param name="client">Discord client</param>
    /// <param name="guild">Server</param>
    /// <param name="configuration">Configuration</param>
    /// <param name="changes">Changed roles</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SendNotification(DiscordSocketClient client, SocketGuild guild, GuildSpecialRankRoleConfigurationData configuration, List<(bool IsGrant, IGuildUser User)> changes)
    {
        var builder = new EmbedBuilder().WithTitle(LocalizationGroup.GetText("RoleAssignment", "Role assignment"))
                                        .WithDescription($"{configuration.Description} ({guild.GetRole(configuration.DiscordRoleId).Mention})")
                                        .WithFooter("Scruffy", "https://cdn.discordapp.com/app-icons/838381119585648650/823930922cbe1e5a9fa8552ed4b2a392.png?size=64")
                                        .WithColor(Color.Green)
                                        .WithTimestamp(DateTime.Now);

        AddUsersField(builder,
                      client,
                      LocalizationGroup.GetText("RemovedRoles", "Removed roles"),
                      changes.Where(obj => obj.IsGrant == false)
                             .Select(obj => obj.User)
                             .ToList());
        AddUsersField(builder,
                      client,
                      LocalizationGroup.GetText("GrantedRoles", "Granted roles"),
                      changes.Where(obj => obj.IsGrant)
                             .Select(obj => obj.User)
                             .ToList());

        var channel = await client.GetChannelAsync(configuration.ChannelId.Value)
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
                foreach (var configuration in GetPointsConfigurations(dbFactory))
                {
                    await AddPoints(client, userManagementService, dbFactory, configuration).ConfigureAwait(false);
                }

                foreach (var configuration in GetRoleConfigurations(dbFactory))
                {
                    await RefreshRoles(client, configuration).ConfigureAwait(false);
                }
            }
        }
    }

    #endregion // LocatedAsyncJob
}