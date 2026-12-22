using Discord;
using Discord.WebSocket;

using Newtonsoft.Json;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Calendar;
using Scruffy.Data.Entity.Repositories.Discord;
using Scruffy.Data.Entity.Repositories.Guild;
using Scruffy.Data.Enumerations.Guild;
using Scruffy.Data.Json.Calendar;
using Scruffy.Data.Services.Calendar;
using Scruffy.Services.Core;
using Scruffy.Services.Core.Extensions;
using Scruffy.Services.Core.Localization;

namespace Scruffy.Services.Calendar;

/// <summary>
/// Refreshing messages of the calendar
/// </summary>
public class CalendarMessageBuilderService : LocatedServiceBase
{
    #region Fields

    /// <summary>
    /// Client
    /// </summary>
    private readonly DiscordSocketClient _discordClient;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="localizationService">Localization service</param>
    /// <param name="discordClient">Discord client</param>
    public CalendarMessageBuilderService(LocalizationService localizationService, DiscordSocketClient discordClient)
        : base(localizationService)
    {
        _discordClient = discordClient;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Refreshing all calendars
    /// </summary>
    /// <param name="serverId">Id of the server</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task RefreshMotds(ulong? serverId)
    {
        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            var now = DateTime.Now;

            var templates = dbFactory.GetRepository<CalendarAppointmentTemplateRepository>()
                                     .GetQuery()
                                     .Select(obj => obj);

            var channels = dbFactory.GetRepository<GuildChannelConfigurationRepository>()
                                    .GetQuery()
                                    .Select(obj => obj);

            foreach (var calendar in dbFactory.GetRepository<GuildRepository>()
                                              .GetQuery()
                                              .Where(obj => serverId == null || obj.DiscordServerId == serverId)
                                              .Select(obj => new
                                                             {
                                                                 Channel = channels.Where(obj2 => obj2.GuildId == obj.Id
                                                                                                  && obj2.Type == GuildChannelConfigurationType.CalendarMessageOfTheDay)
                                                                                   .Select(obj2 => new
                                                                                                   {
                                                                                                       ChannelId = obj2.DiscordChannelId,
                                                                                                       MessageId = obj2.DiscordMessageId
                                                                                                   })
                                                                                   .FirstOrDefault(),
                                                                 Appointments = templates.Where(obj2 => obj2.DiscordServerId == obj.DiscordServerId)
                                                                                         .SelectMany(obj2 => obj2.CalendarAppointments
                                                                                                                 .Where(obj3 => obj3.TimeStamp > now
                                                                                                                                && obj2.CalendarAppointments.Any(obj4 => obj4.TimeStamp > now
                                                                                                                                                                         && obj4.TimeStamp < obj3.TimeStamp) == false)
                                                                                                                 .Select(obj3 => new
                                                                                                                                 {
                                                                                                                                     obj3.TimeStamp,
                                                                                                                                     obj2.Description
                                                                                                                                 }))
                                                                                         .OrderBy(obj2 => obj2.TimeStamp)
                                                                                         .ToList()
                                                             })
                                              .Where(obj => obj.Channel.ChannelId > 0)
                                              .ToList())
            {
                var messageBuilder = new StringBuilder();

                messageBuilder.AppendLine("--------------------");

                foreach (var appointment in calendar.Appointments)
                {
                    var currentLine = LocalizationGroup.GetFormattedText("MotdFormat",
                                                                         "{0} - {1}, {2:dd.MM.} at {2:HH:mm}",
                                                                         appointment.Description,
                                                                         LocalizationGroup.CultureInfo.DateTimeFormat.GetDayName(appointment.TimeStamp.DayOfWeek),
                                                                         appointment.TimeStamp);

                    if (messageBuilder.Length + currentLine.Length > 900)
                    {
                        break;
                    }

                    messageBuilder.AppendLine(currentLine);
                }

                messageBuilder.Append("--------------------");

                var channel = await _discordClient.GetChannelAsync(calendar.Channel.ChannelId)
                                                  .ConfigureAwait(false);

                if (channel is IMessageChannel messageChannel)
                {
                    await messageChannel.SendMessageAsync(embed: new EmbedBuilder().WithTitle(LocalizationGroup.GetText("Motd", "Message of the day:"))
                                                                                   .WithDescription(Format.Code(messageBuilder.ToString()))
                                                                                   .WithColor(Color.Green)
                                                                                   .WithFooter("Scruffy", "https://cdn.discordapp.com/app-icons/838381119585648650/823930922cbe1e5a9fa8552ed4b2a392.png?size=64")
                                                                                   .WithTimestamp(DateTime.Now)
                                                                                   .Build())
                                        .ConfigureAwait(false);
                }
            }
        }
    }

    /// <summary>
    /// Refreshing all calendars
    /// </summary>
    /// <param name="serverId">Id of the server</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task RefreshMessages(ulong? serverId)
    {
        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            foreach (var calendar in GetCalendars(dbFactory, serverId))
            {
                await RefreshMessage(calendar).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Get all calendars which have an overview message
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="serverId">Id of the server</param>
    /// <returns>Calendars</returns>
    private static List<CalendarMessageData> GetCalendars(RepositoryFactory dbFactory, ulong? serverId)
    {
        var now = DateTime.Now;

        var appointments = dbFactory.GetRepository<CalendarAppointmentRepository>()
                                    .GetQuery()
                                    .Where(obj => obj.TimeStamp > now);

        var channels = dbFactory.GetRepository<GuildChannelConfigurationRepository>()
                                .GetQuery()
                                .Select(obj => obj);

        var discordAccounts = dbFactory.GetRepository<DiscordAccountRepository>()
                                       .GetQuery()
                                       .Select(obj => obj);

        return dbFactory.GetRepository<GuildRepository>()
                        .GetQuery()
                        .Where(obj => serverId == null || obj.DiscordServerId == serverId)
                        .Select(obj => new CalendarMessageData
                                       {
                                           DiscordServerId = obj.DiscordServerId,
                                           Channel = channels.Where(obj2 => obj2.GuildId == obj.Id
                                                                            && obj2.Type == GuildChannelConfigurationType.CalendarOverview)
                                                             .Select(obj2 => new CalendarMessageChannelData
                                                                             {
                                                                                 ChannelId = obj2.DiscordChannelId,
                                                                                 MessageId = obj2.DiscordMessageId,
                                                                                 AdditionalData = obj2.AdditionalData
                                                                             })
                                                             .FirstOrDefault(),
                                           Appointments = appointments.Where(obj2 => obj2.CalendarAppointmentTemplate.DiscordServerId == obj.DiscordServerId)
                                                                      .Select(obj2 => new CalendarMessageAppointmentData
                                                                                      {
                                                                                          TimeStamp = obj2.TimeStamp,
                                                                                          Description = obj2.CalendarAppointmentTemplate.Description,
                                                                                          DiscordEventId = obj2.DiscordEventId,
                                                                                          LeaderId = discordAccounts.Where(obj3 => obj3.UserId == obj2.LeaderId)
                                                                                                                    .Select(obj3 => (ulong?)obj3.Id)
                                                                                                                    .FirstOrDefault()
                                                                                      })
                                                                      .OrderBy(obj2 => obj2.TimeStamp)
                                                                      .ToList(),
                                           Templates = appointments.Where(obj2 => obj2.CalendarAppointmentTemplate.DiscordServerId == obj.DiscordServerId
                                                                                  && obj2.CalendarAppointmentTemplate.Uri != null)
                                                                   .Select(obj2 => new CalendarMessageTemplateData
                                                                                   {
                                                                                       Description = obj2.CalendarAppointmentTemplate.Description,
                                                                                       Uri = obj2.CalendarAppointmentTemplate.Uri
                                                                                   })
                                                                   .OrderBy(obj2 => obj2.Description)
                                                                   .Distinct()
                                                                   .ToList()
                                       })
                        .Where(obj => obj.Channel.ChannelId > 0)
                        .ToList();
    }

    /// <summary>
    /// Add the links of the appointments
    /// </summary>
    /// <param name="builder">Embed builder</param>
    /// <param name="templates">Templates</param>
    private void AddTemplatesField(EmbedBuilder builder, List<CalendarMessageTemplateData> templates)
    {
        if (templates.Count == 0)
        {
            return;
        }

        var appointmentLinks = new StringBuilder();

        foreach (var template in templates)
        {
            appointmentLinks.AppendLine($" > {Format.Url(template.Description, template.Uri)}");
        }

        builder.AddField(LocalizationGroup.GetText("Appointments", "Appointments"),
                         appointmentLinks.ToString());
    }

    /// <summary>
    /// Refresh the overview message of a calendar
    /// </summary>
    /// <param name="calendar">Calendar</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task RefreshMessage(CalendarMessageData calendar)
    {
        var builder = new EmbedBuilder();

        var additionalData = JsonConvert.DeserializeObject<AdditionalCalendarChannelData>(calendar.Channel.AdditionalData);

        builder.WithTitle(additionalData.Title);
        builder.WithDescription(additionalData.Description);
        builder.WithFooter("Scruffy", "https://cdn.discordapp.com/app-icons/838381119585648650/823930922cbe1e5a9fa8552ed4b2a392.png?size=64");
        builder.WithThumbnailUrl("https://cdn.discordapp.com/attachments/847555191842537552/870776562943946782/12382200801557740332-512.png");
        builder.WithColor(Color.Green);
        builder.WithTimestamp(DateTime.Now);

        AddAppointmentFields(builder, calendar);
        AddTemplatesField(builder, calendar.Templates);

        var channel = await _discordClient.GetChannelAsync(calendar.Channel.ChannelId)
                                          .ConfigureAwait(false);

        if (channel is not IMessageChannel messageChannel)
        {
            return;
        }

        var message = await messageChannel.GetMessageAsync(calendar.Channel.MessageId.Value)
                                          .ConfigureAwait(false);

        if (message is not IUserMessage userMessage)
        {
            return;
        }

        var componentsBuilder = new ComponentBuilder();

        componentsBuilder.WithButton(LocalizationGroup.GetText("ButtonAppointmentLead", "Leading"), "calendar;lead;configuration;");

        await userMessage.ModifyAsync(obj =>
                                      {
                                          obj.Content = string.Empty;
                                          obj.Embed = builder.Build();
                                          obj.Components = componentsBuilder.Build();
                                      })
                         .ConfigureAwait(false);
    }

    /// <summary>
    /// Add the appointments, grouped by month and week
    /// </summary>
    /// <param name="builder">Embed builder</param>
    /// <param name="calendar">Calendar</param>
    private void AddAppointmentFields(EmbedBuilder builder, CalendarMessageData calendar)
    {
        const int maximumFieldCount = 6;
        const int maximumFieldLength = 1024;

        if (calendar.Appointments.Count == 0)
        {
            return;
        }

        var previousTimeStamp = calendar.Appointments[0].TimeStamp;
        var fieldTitle = GetMonthTitle(previousTimeStamp);
        var fieldCounter = 0;
        var stringBuilder = new StringBuilder();

        foreach (var appointment in calendar.Appointments)
        {
            var line = GetAppointmentLine(appointment, calendar.DiscordServerId);

            if (previousTimeStamp.Month != appointment.TimeStamp.Month
                || previousTimeStamp.GetIso8601WeekOfYear() != appointment.TimeStamp.GetIso8601WeekOfYear()
                || stringBuilder.Length + line.Length > maximumFieldLength)
            {
                builder.AddField(fieldTitle, stringBuilder.ToString());

                fieldCounter++;

                if (fieldCounter >= maximumFieldCount)
                {
                    return;
                }

                stringBuilder.Clear();

                fieldTitle = GetNextFieldTitle(previousTimeStamp, appointment.TimeStamp);
            }

            stringBuilder.AppendLine(line);

            previousTimeStamp = appointment.TimeStamp;
        }

        builder.AddField(fieldTitle, stringBuilder.ToString());
    }

    /// <summary>
    /// Get the line of an appointment
    /// </summary>
    /// <param name="appointment">Appointment</param>
    /// <param name="serverId">Id of the server</param>
    /// <returns>Line</returns>
    private string GetAppointmentLine(CalendarMessageAppointmentData appointment, ulong serverId)
    {
        var dayName = LocalizationGroup.CultureInfo.DateTimeFormat.GetDayName(appointment.TimeStamp.DayOfWeek)[..2];
        var description = appointment.DiscordEventId == null
                              ? appointment.Description
                              : Format.Url(appointment.Description, $"https://discord.com/events/{serverId}/{appointment.DiscordEventId}");

        var line = $"`({dayName}) {appointment.TimeStamp.ToString("g", LocalizationGroup.CultureInfo)}` {description}";

        if (appointment.LeaderId != null)
        {
            line += $" ({_discordClient.GetUser(appointment.LeaderId.Value).Mention})";
        }

        return line;
    }

    /// <summary>
    /// Get the title of a field which follows another one
    /// </summary>
    /// <param name="previousTimeStamp">Time stamp of the last appointment of the previous field</param>
    /// <param name="timeStamp">Time stamp of the first appointment of the field</param>
    /// <returns>Title</returns>
    private string GetNextFieldTitle(DateTime previousTimeStamp, DateTime timeStamp)
    {
        if (previousTimeStamp.Month != timeStamp.Month)
        {
            return GetMonthTitle(timeStamp);
        }

        return previousTimeStamp.GetIso8601WeekOfYear() == timeStamp.GetIso8601WeekOfYear()
                   ? "\u200B"
                   : GetWeekTitle(timeStamp);
    }

    /// <summary>
    /// Get the title of the first field of a month
    /// </summary>
    /// <param name="timeStamp">Time stamp of the first appointment of the field</param>
    /// <returns>Title</returns>
    private string GetMonthTitle(DateTime timeStamp)
    {
        return $"{LocalizationGroup.CultureInfo.DateTimeFormat.GetMonthName(timeStamp.Month)} {timeStamp.Year}\n\n{GetWeekTitle(timeStamp)}";
    }

    /// <summary>
    /// Get the title of the first field of a week
    /// </summary>
    /// <param name="timeStamp">Time stamp of the first appointment of the field</param>
    /// <returns>Title</returns>
    private string GetWeekTitle(DateTime timeStamp)
    {
        return $"{LocalizationGroup.GetText("WeekNumber", "Week")} {timeStamp.GetIso8601WeekOfYear()}";
    }

    #endregion // Methods
}