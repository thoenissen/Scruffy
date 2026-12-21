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
                foreach (var configuration in dbFactory.GetRepository<GuildSpecialRankConfigurationRepository>()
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
                                                       .ToList())
                {
                    var points = new List<(ulong UserId, double Points)>();

                    var guild = client.GetGuild(configuration.DiscordServerId);

                    await foreach (var users in guild.GetUsersAsync().ConfigureAwait(false))
                    {
                        foreach (var user in users)
                        {
                            points.AddRange(GuildSpecialRankEvaluator.GetRolePoints(configuration, user.RoleIds)
                                                                     .Select(obj => (user.Id, obj)));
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

                var channels = dbFactory.GetRepository<GuildChannelConfigurationRepository>()
                                        .GetQuery()
                                        .Select(obj => obj);

                foreach (var configuration in dbFactory.GetRepository<GuildSpecialRankConfigurationRepository>()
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
                                                       .ToList())
                {
                    var actions = new List<(bool IsGrant, IGuildUser User, ulong RoleId)>();

                    var guild = client.GetGuild(configuration.DiscordServerId);

                    await foreach (var users in guild.GetUsersAsync()
                                                     .ConfigureAwait(false))
                    {
                        foreach (var user in users)
                        {
                            var isGrant = GuildSpecialRankEvaluator.IsRoleToBeGranted(configuration, user.Id, user.RoleIds);

                            if (isGrant != null)
                            {
                                actions.Add((isGrant.Value, user, configuration.DiscordRoleId));
                            }
                        }
                    }

                    if (actions.Count > 0)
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

                                        LoggingService.AddJobLogEntry(LogEntryLevel.Warning, nameof(GuildSpecialRankPointsJob), $"Role granted: configuration {configuration.Id}; user: {user.Id}; role: {role.Id}");
                                    }
                                    else
                                    {
                                        await user.RemoveRoleAsync(role)
                                                  .ConfigureAwait(false);

                                        LoggingService.AddJobLogEntry(LogEntryLevel.Warning, nameof(GuildSpecialRankPointsJob), $"Role revoked: configuration {configuration.Id}; user: {user.Id}; role: {role.Id}");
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

                        if (configuration.ChannelId != null)
                        {
                            var builder = new EmbedBuilder().WithTitle(LocalizationGroup.GetText("RoleAssignment", "Role assignment"))
                                                            .WithDescription($"{configuration.Description} ({guild.GetRole(configuration.DiscordRoleId).Mention})")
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

                            var channel = await client.GetChannelAsync(configuration.ChannelId.Value)
                                                      .ConfigureAwait(false);

                            if (channel is IMessageChannel messageChannel)
                            {
                                await messageChannel.SendMessageAsync(embed: builder.Build())
                                                    .ConfigureAwait(false);
                            }
                        }
                        else
                        {
                            LoggingService.AddJobLogEntry(LogEntryLevel.Warning, nameof(GuildSpecialRankPointsJob), $"No notification channel for configuration {configuration.Id}");
                        }
                    }
                }
            }
        }
    }

    #endregion // LocatedAsyncJob
}