using Discord;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Raid;
using Scruffy.Data.Services.Raid;
using Scruffy.Services.Core;
using Scruffy.Services.Core.Localization;
using Scruffy.Services.Discord;

namespace Scruffy.Services.Raid;

/// <summary>
/// Building the lfg message
/// </summary>
public class RaidMessageBuilder : LocatedServiceBase
{
    #region Fields

    /// <summary>
    /// Raid roles
    /// </summary>
    private static List<SelectMenuOptionBuilder> _entries;

    /// <summary>
    /// Discord client
    /// </summary>
    private readonly IDiscordClient _client;

    /// <summary>
    /// Raid roles service
    /// </summary>
    private readonly RaidRolesService _raidRolesService;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="client">Discord client</param>
    /// <param name="localizationService">Localization service</param>
    /// <param name="raidRolesService">Raid roles service</param>
    public RaidMessageBuilder(IDiscordClient client, LocalizationService localizationService, RaidRolesService raidRolesService)
        : base(localizationService)
    {
        _client = client;
        _raidRolesService = raidRolesService;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Refresh the message
    /// </summary>
    /// <param name="configurationId">Id of the configuration</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task RefreshMessageAsync(long configurationId)
    {
        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            var appointment = GetAppointment(dbFactory, configurationId);

            if (appointment == null)
            {
                return;
            }

            var channel = await _client.GetChannelAsync(appointment.ChannelId)
                                       .ConfigureAwait(false);

            if (channel is not IMessageChannel messageChannel)
            {
                return;
            }

            var message = await messageChannel.GetMessageAsync(appointment.MessageId)
                                              .ConfigureAwait(false);

            if (message is not IUserMessage userMessage)
            {
                return;
            }

            var builder = await CreateEmbed(appointment).ConfigureAwait(false);
            var componentsBuilder = BuildComponents(configurationId, appointment);

            await userMessage.ModifyAsync(obj =>
                                          {
                                              obj.Content = "\u200b";
                                              obj.Embed = builder.Build();
                                              obj.Components = componentsBuilder.Build();
                                          })
                             .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Get the current appointment
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="configurationId">Id of the configuration</param>
    /// <returns>Appointment or <see langword="null"/> if there is none</returns>
    private static RaidAppointmentMessageData GetAppointment(RepositoryFactory dbFactory, long configurationId)
    {
        var currentRaidPoints = dbFactory.GetRepository<RaidCurrentUserPointsRepository>()
                                         .GetQuery()
                                         .Select(obj => obj);

        return dbFactory.GetRepository<RaidAppointmentRepository>()
                        .GetQuery()
                        .Where(obj => obj.ConfigurationId == configurationId
                                      && obj.IsCommitted == false)
                        .OrderByDescending(obj => obj.TimeStamp)
                        .Select(obj => new RaidAppointmentMessageData
                                       {
                                           TimeStamp = obj.TimeStamp,
                                           Deadline = obj.Deadline,
                                           ChannelId = obj.RaidDayConfiguration.DiscordChannelId,
                                           MessageId = obj.RaidDayConfiguration.DiscordMessageId,
                                           AliasName = obj.RaidDayConfiguration.AliasName,
                                           Thumbnail = obj.RaidDayTemplate.Thumbnail,
                                           Title = obj.RaidDayTemplate.Title,
                                           Description = obj.RaidDayTemplate.Description,
                                           GroupCount = obj.GroupCount,

                                           ExperienceLevels = obj.RaidDayTemplate
                                                                 .RaidExperienceAssignments
                                                                 .Select(obj2 => new RaidAppointmentMessageExperienceLevel
                                                                                 {
                                                                                     Id = obj2.RaidExperienceLevel.Id,
                                                                                     DiscordEmoji = obj2.RaidExperienceLevel.DiscordEmoji,
                                                                                     Description = obj2.RaidExperienceLevel.Description,
                                                                                     Rank = obj2.RaidExperienceLevel.Rank,
                                                                                     Count = obj2.Count
                                                                                 })
                                                                 .ToList(),

                                           Registrations = obj.RaidRegistrations
                                                              .Select(obj3 => new RaidAppointmentRegistrationData
                                                                              {
                                                                                  DiscordAccountId = obj3.User
                                                                                                         .DiscordAccounts
                                                                                                         .Select(obj4 => obj4.Id)
                                                                                                         .FirstOrDefault(),
                                                                                  Points = currentRaidPoints.Where(obj4 => obj4.UserId == obj3.UserId)
                                                                                                            .Select(obj4 => obj4.Points)
                                                                                                            .FirstOrDefault(),
                                                                                  LineupExperienceLevelId = obj3.LineupExperienceLevelId,
                                                                                  ExperienceLevelId = (int?)obj3.User.RaidExperienceLevel.Id,
                                                                                  ExperienceLevelDiscordEmote = (ulong?)obj3.User.RaidExperienceLevel.DiscordEmoji,
                                                                                  Roles = obj3.RaidRegistrationRoleAssignments
                                                                                              .Select(obj4 => obj4.Role)
                                                                                              .ToList(),
                                                                                  RegistrationTimeStamp = obj3.RegistrationTimeStamp
                                                                              })
                                                              .ToList()
                                       })
                        .FirstOrDefault();
    }

    /// <summary>
    /// Create the embed
    /// </summary>
    /// <param name="appointment">Appointment</param>
    /// <returns>Embed builder</returns>
    private async Task<EmbedBuilder> CreateEmbed(RaidAppointmentMessageData appointment)
    {
        var builder = new EmbedBuilder();

        foreach (var slot in appointment.ExperienceLevels
                                        .OrderBy(obj => obj.Rank))
        {
            await AddSlotFields(builder, appointment, slot).ConfigureAwait(false);
        }

        await AddSubstitutesBenchFields(builder, appointment).ConfigureAwait(false);

        builder.WithTitle($"{appointment.Title} - {appointment.TimeStamp.ToString("g", LocalizationGroup.CultureInfo)}");
        builder.WithDescription(appointment.Description);
        builder.WithThumbnailUrl(appointment.Thumbnail);
        builder.WithColor(Color.Green);
        builder.WithFooter("Scruffy", "https://cdn.discordapp.com/app-icons/838381119585648650/823930922cbe1e5a9fa8552ed4b2a392.png?size=64");
        builder.WithTimestamp(DateTime.Now);

        return builder;
    }

    /// <summary>
    /// Add the users who are lined up for an experience level
    /// </summary>
    /// <param name="builder">Embed builder</param>
    /// <param name="appointment">Appointment</param>
    /// <param name="slot">Experience level</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AddSlotFields(EmbedBuilder builder, RaidAppointmentMessageData appointment, RaidAppointmentMessageExperienceLevel slot)
    {
        var registrations = appointment.Registrations
                                       .Where(obj => obj.LineupExperienceLevelId == slot.Id)
                                       .OrderByDescending(obj => obj.Points)
                                       .ToList();

        var fieldWriter = new EmbedFieldWriter(builder, $"{DiscordEmoteService.GetGuildEmote(_client, slot.DiscordEmoji)} {slot.Description} ({registrations.Count}/{slot.Count * appointment.GroupCount})");

        foreach (var registration in registrations)
        {
            var discordUser = await _client.GetUserAsync(registration.DiscordAccountId)
                                           .ConfigureAwait(false);

            var line = $" > {GetRoleEmotes(registration)} {discordUser.Mention}";

            if (registration.LineupExperienceLevelId != registration.ExperienceLevelId
                && registration.ExperienceLevelDiscordEmote != null)
            {
                line += $" {DiscordEmoteService.GetGuildEmote(_client, registration.ExperienceLevelDiscordEmote.Value)}";
            }

            fieldWriter.Append($"{line}\n");
        }

        fieldWriter.Complete();
    }

    /// <summary>
    /// Add the users who are not lined up
    /// </summary>
    /// <param name="builder">Embed builder</param>
    /// <param name="appointment">Appointment</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AddSubstitutesBenchFields(EmbedBuilder builder, RaidAppointmentMessageData appointment)
    {
        var fieldWriter = new EmbedFieldWriter(builder, LocalizationGroup.GetText("SubstitutesBench", "Substitutes bench"));

        foreach (var registration in appointment.Registrations
                                                .Where(obj => obj.LineupExperienceLevelId == null)
                                                .OrderByDescending(obj => obj.RegistrationTimeStamp < appointment.Deadline ? obj.Points : 0D)
                                                .ThenBy(obj => obj.RegistrationTimeStamp))
        {
            var discordUser = await _client.GetUserAsync(registration.DiscordAccountId)
                                           .ConfigureAwait(false);

            var experienceLevelEmote = registration.ExperienceLevelDiscordEmote != null
                                           ? DiscordEmoteService.GetGuildEmote(_client, registration.ExperienceLevelDiscordEmote.Value)
                                           : null;

            fieldWriter.Append($" > {GetRoleEmotes(registration)} {discordUser.Mention} {experienceLevelEmote}{Environment.NewLine}");
        }

        fieldWriter.Complete();
    }

    /// <summary>
    /// Get the emotes of the roles of a user
    /// </summary>
    /// <param name="registration">Registration</param>
    /// <returns>Emotes of the roles or a question mark if there are none</returns>
    private string GetRoleEmotes(RaidAppointmentRegistrationData registration)
    {
        return registration.Roles?.Count > 0
                   ? string.Join(", ", registration.Roles.Select(obj => _raidRolesService.GetDescriptionAsEmoji(obj)))
                   : DiscordEmoteService.GetQuestionMarkEmote(_client).ToString();
    }

    /// <summary>
    /// Create the components
    /// </summary>
    /// <param name="configurationId">Id of the configuration</param>
    /// <param name="appointment">Appointment</param>
    /// <returns>Component builder</returns>
    private ComponentBuilder BuildComponents(long configurationId, RaidAppointmentMessageData appointment)
    {
        var componentsBuilder = new ComponentBuilder();

        componentsBuilder.WithButton(LocalizationGroup.GetText("Join", "Join"),
                                     InteractivityService.GetPermanentCustomId("raid",
                                                                               "join",
                                                                               appointment.AliasName),
                                     ButtonStyle.Secondary,
                                     DiscordEmoteService.GetCheckEmote(_client),
                                     null,
                                     appointment.TimeStamp <= DateTime.Now);

        if (appointment.Deadline > DateTime.Now
            && appointment.TimeStamp > DateTime.Now)
        {
            componentsBuilder.WithSelectMenu($"raid;select_roles;{configurationId}",
                                             GetRaidRoleOptions(),
                                             LocalizationGroup.GetText("ChooseRoleDescription", "Chose your roles..."),
                                             1,
                                             9);
        }

        componentsBuilder.WithButton(LocalizationGroup.GetText("Leave", "Leave"),
                                     InteractivityService.GetPermanentCustomId("raid",
                                                                               "leave",
                                                                               appointment.AliasName),
                                     ButtonStyle.Secondary,
                                     DiscordEmoteService.GetCrossEmote(_client),
                                     null,
                                     appointment.TimeStamp <= DateTime.Now);

        return componentsBuilder;
    }

    /// <summary>
    /// Raid role selection options
    /// </summary>
    /// <returns>List of options</returns>
    private List<SelectMenuOptionBuilder> GetRaidRoleOptions()
    {
        if (_entries == null)
        {
            _entries = [];

            using (var dbFactory = RepositoryFactory.CreateInstance())
            {
                var roles = dbFactory.GetRepository<RaidRoleRepository>()
                                     .GetQuery()
                                     .OrderBy(obj => obj.Id)
                                     .ToList();

                foreach (var role in roles)
                {
                    _entries.Add(new SelectMenuOptionBuilder().WithLabel(_raidRolesService.GetDescriptionAsText(role))
                                                              .WithEmote(DiscordEmoteService.GetGuildEmote(_client, role.DiscordEmojiId))
                                                              .WithValue(role.Id.ToString()));
                }
            }
        }

        return _entries;
    }

    #endregion // Methods
}