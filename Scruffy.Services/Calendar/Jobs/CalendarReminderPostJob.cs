using Discord;
using Discord.WebSocket;

using Microsoft.Extensions.DependencyInjection;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Calendar;
using Scruffy.Data.Entity.Repositories.Guild;
using Scruffy.Data.Enumerations.Guild;
using Scruffy.Services.Core;
using Scruffy.Services.Core.JobScheduler;

namespace Scruffy.Services.Calendar.Jobs;

/// <summary>
/// Posting a weekly reminder
/// </summary>
public class CalendarReminderPostJob : LocatedAsyncJob
{
    #region Fields

    /// <summary>
    /// Id of the reminder
    /// </summary>
    private readonly long _id;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="id">Id</param>
    public CalendarReminderPostJob(long id)
    {
        _id = id;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Keeps the posted message if its text is still up to date, otherwise deletes it
    /// </summary>
    /// <param name="messageChannel">Channel of the message</param>
    /// <param name="messageId">Id of the message</param>
    /// <param name="messageText">Current text of the reminder</param>
    /// <returns>Was the message kept?</returns>
    private static async Task<bool> KeepOrDeleteMessage(IMessageChannel messageChannel, ulong messageId, string messageText)
    {
        var message = await messageChannel.GetMessageAsync(messageId)
                                          .ConfigureAwait(false);

        if (message == null)
        {
            return false;
        }

        if (message.Content == messageText)
        {
            return true;
        }

        await message.DeleteAsync()
                     .ConfigureAwait(false);

        return false;
    }

    /// <summary>
    /// Get the text of the reminder
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="discordClient">Discord client</param>
    /// <param name="leaderDiscordAccountId">Discord account id of the leader</param>
    /// <param name="isLeaderNeeded">Does the appointment need a leader?</param>
    /// <param name="reminderMessage">Configured reminder message</param>
    /// <param name="description">Description of the appointment</param>
    /// <returns>Text of the reminder</returns>
    private async Task<string> GetMessageText(RepositoryFactory dbFactory, DiscordSocketClient discordClient, ulong? leaderDiscordAccountId, bool isLeaderNeeded, string reminderMessage, string description)
    {
        if (leaderDiscordAccountId != null)
        {
            var leader = await discordClient.GetUserAsync(leaderDiscordAccountId.Value)
                                            .ConfigureAwait(false);

            return $"{reminderMessage}{Environment.NewLine}{Environment.NewLine}{LocalizationGroup.GetFormattedText("Leader", "Appointment leader: {0}", leader?.Mention)}";
        }

        return isLeaderNeeded
                   ? GetMissingLeaderText(dbFactory, description)
                   : reminderMessage;
    }

    /// <summary>
    /// Get the text for an appointment without the required leader
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="description">Description of the appointment</param>
    /// <returns>Text of the reminder</returns>
    private string GetMissingLeaderText(RepositoryFactory dbFactory, string description)
    {
        var messageText = LocalizationGroup.GetFormattedText("MissingLeader", "Hello Guild member.\n\nThe appointment '{0}' can unfortunately not take place due to missing appointment lead.", description);

        var calenderChannelId = dbFactory.GetRepository<GuildChannelConfigurationRepository>()
                                         .GetQuery()
                                         .Where(obj => obj.Type == GuildChannelConfigurationType.CalendarOverview)
                                         .Select(obj => obj.DiscordChannelId)
                                         .FirstOrDefault();

        if (calenderChannelId > 0)
        {
            messageText = $"{messageText}{Environment.NewLine}{Environment.NewLine}{LocalizationGroup.GetFormattedText("CalenderChannelRemark", "If you would like to take the lead on the appointment, you can sign up in {0}.", $"<#{calenderChannelId}>")}";

            var explanationChannelId = dbFactory.GetRepository<GuildChannelConfigurationRepository>()
                                                .GetQuery()
                                                .Where(obj => obj.Type == GuildChannelConfigurationType.CalendarLeadExplanation)
                                                .Select(obj => obj.DiscordChannelId)
                                                .FirstOrDefault();

            if (explanationChannelId > 0)
            {
                messageText = $"{messageText} {LocalizationGroup.GetFormattedText("CalendarLeadRemark", "For more information about the lead, see {0}.", $"<#{explanationChannelId}>")}";
            }
        }

        return messageText;
    }

    #endregion // Methods

    #region LocatedAsyncJob

    /// <inheritdoc/>
    public override async Task ExecuteOverrideAsync()
    {
        var serviceProvider = ServiceProviderContainer.Current.GetServiceProvider();

        await using (serviceProvider.ConfigureAwait(false))
        {
            using (var dbFactory = RepositoryFactory.CreateInstance())
            {
                var channels = dbFactory.GetRepository<GuildChannelConfigurationRepository>()
                                        .GetQuery()
                                        .Select(obj => obj);

                var data = dbFactory.GetRepository<CalendarAppointmentRepository>()
                                    .GetQuery()
                                    .Where(obj => obj.Id == _id)
                                    .Select(obj => new
                                                   {
                                                       ChannelId = channels.Where(obj2 => obj2.Guild.DiscordServerId == obj.CalendarAppointmentTemplate.DiscordServerId
                                                                                          && obj2.Type == GuildChannelConfigurationType.CalendarReminder)
                                                                           .Select(obj2 => obj2.DiscordChannelId)
                                                                           .FirstOrDefault(),
                                                       obj.DiscordChannelId,
                                                       obj.DiscordMessageId,
                                                       LeaderDiscordAccountId = obj.Leader
                                                                                   .DiscordAccounts
                                                                                   .Select(obj2 => (ulong?)obj2.Id)
                                                                                   .FirstOrDefault(),
                                                       obj.CalendarAppointmentTemplate.Description,
                                                       obj.CalendarAppointmentTemplate.ReminderMessage,
                                                       IsLeaderNeeded = obj.CalendarAppointmentTemplate.DiscordVoiceChannel != null
                                                   })
                                    .FirstOrDefault(obj => obj.ChannelId > 0);

                if (data?.ChannelId != null)
                {
                    var discordClient = serviceProvider.GetRequiredService<DiscordSocketClient>();

                    var channel = await discordClient.GetChannelAsync(data.ChannelId)
                                                     .ConfigureAwait(false);

                    if (channel is IMessageChannel messageChannel)
                    {
                        var messageText = await GetMessageText(dbFactory,
                                                               discordClient,
                                                               data.LeaderDiscordAccountId,
                                                               data.IsLeaderNeeded,
                                                               data.ReminderMessage,
                                                               data.Description).ConfigureAwait(false);

                        var isUpToDate = data.DiscordChannelId != null
                                         && data.DiscordMessageId != null
                                         && await KeepOrDeleteMessage(messageChannel, data.DiscordMessageId.Value, messageText).ConfigureAwait(false);

                        if (isUpToDate == false)
                        {
                            var message = await messageChannel.SendMessageAsync(messageText, flags: MessageFlags.SuppressEmbeds)
                                                              .ConfigureAwait(false);

                            dbFactory.GetRepository<CalendarAppointmentRepository>()
                                     .Refresh(obj => obj.Id == _id,
                                              obj =>
                                              {
                                                  obj.DiscordChannelId = data.ChannelId;
                                                  obj.DiscordMessageId = message.Id;
                                              });
                        }
                    }
                }
            }
        }
    }

    #endregion // LocatedAsyncJob
}