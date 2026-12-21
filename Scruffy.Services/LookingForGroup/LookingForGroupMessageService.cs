using Discord;
using Discord.WebSocket;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Discord;
using Scruffy.Data.Entity.Repositories.LookingForGroup;
using Scruffy.Data.Services.LookingForGroup;
using Scruffy.Services.Core;
using Scruffy.Services.Core.Localization;
using Scruffy.Services.Discord;

namespace Scruffy.Services.LookingForGroup;

/// <summary>
/// Looking for group message service
/// </summary>
public class LookingForGroupMessageService : LocatedServiceBase
{
    #region Fields

    /// <summary>
    /// Discord client
    /// </summary>
    private readonly DiscordSocketClient _discordClient;

    /// <summary>
    /// Repository factory
    /// </summary>
    private readonly RepositoryFactory _repositoryFactory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="localizationService">Localization service</param>
    /// <param name="discordClient">Discord client</param>
    /// <param name="repositoryFactory">Repository factory</param>
    public LookingForGroupMessageService(LocalizationService localizationService,
                                         DiscordSocketClient discordClient,
                                         RepositoryFactory repositoryFactory)
        : base(localizationService)
    {
        _discordClient = discordClient;
        _repositoryFactory = repositoryFactory;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Refresh message
    /// </summary>
    /// <param name="appointmentId">Id of the appointment</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task RefreshMessage(int appointmentId)
    {
        var appointmentData = GetAppointment(appointmentId);

        if (appointmentData == null)
        {
            return;
        }

        var channel = await _discordClient.GetChannelAsync(appointmentData.ChannelId)
                                          .ConfigureAwait(false);

        if (channel is not ITextChannel textChannel)
        {
            return;
        }

        var message = await textChannel.GetMessageAsync(appointmentData.MessageId)
                                       .ConfigureAwait(false);

        if (message is not IUserMessage userMessage)
        {
            return;
        }

        var embedBuilder = CreateEmbed(appointmentData);
        var componentsBuilder = CreateComponents(appointmentId, textChannel.GuildId, appointmentData.ThreadId);

        await userMessage.ModifyAsync(obj =>
                                      {
                                          obj.Content = string.Empty;
                                          obj.Embed = embedBuilder.Build();
                                          obj.Components = componentsBuilder.Build();
                                      })
                         .ConfigureAwait(false);
    }

    /// <summary>
    /// Get an appointment
    /// </summary>
    /// <param name="appointmentId">Id of the appointment</param>
    /// <returns>Appointment or <see langword="null"/> if it doesn't exist</returns>
    private LookingForGroupMessageData GetAppointment(int appointmentId)
    {
        var discordAccountQuery = _repositoryFactory.GetRepository<DiscordAccountRepository>()
                                                    .GetQuery()
                                                    .Select(obj => obj);

        return _repositoryFactory.GetRepository<LookingForGroupAppointmentRepository>()
                                 .GetQuery()
                                 .Where(obj => obj.Id == appointmentId)
                                 .Select(obj => new LookingForGroupMessageData
                                                {
                                                    ChannelId = obj.ChannelId,
                                                    MessageId = obj.MessageId,
                                                    Title = obj.Title,
                                                    Description = obj.Description,
                                                    ThreadId = obj.ThreadId,
                                                    Date = obj.Date,
                                                    ParticipantCount = obj.ParticipantCount,
                                                    Participants = obj.Participants
                                                                      .Select(obj2 => new LookingForGroupMessageParticipantData
                                                                                      {
                                                                                          RegistrationTimeStamp = obj2.RegistrationTimeStamp,
                                                                                          UserId = discordAccountQuery.Where(obj3 => obj3.UserId == obj2.UserId)
                                                                                                                      .Select(obj3 => obj3.Id)
                                                                                                                      .FirstOrDefault()
                                                                                      })
                                                                      .ToList()
                                                })
                                 .FirstOrDefault();
    }

    /// <summary>
    /// Create the embed
    /// </summary>
    /// <param name="appointmentData">Appointment</param>
    /// <returns>Embed builder</returns>
    private EmbedBuilder CreateEmbed(LookingForGroupMessageData appointmentData)
    {
        var embedBuilder = new EmbedBuilder().WithTitle($"LFG: {appointmentData.Title}")
                                             .WithFooter("Scruffy", "https://cdn.discordapp.com/app-icons/838381119585648650/823930922cbe1e5a9fa8552ed4b2a392.png?size=64")
                                             .WithColor(Color.Green)
                                             .WithTimestamp(DateTime.Now)
                                             .WithThumbnailUrl("https://cdn.discordapp.com/attachments/982003562462724186/1018981799759716432/unknown.png");

        if (string.IsNullOrWhiteSpace(appointmentData.Description) == false)
        {
            embedBuilder.WithDescription(appointmentData.Description);
        }

        if (appointmentData.Date != null)
        {
            embedBuilder.AddField(LocalizationGroup.GetText("Date", "Date"),
                                  $"<t:{new DateTimeOffset(appointmentData.Date.Value).ToUnixTimeSeconds()}:f> (<t:{new DateTimeOffset(appointmentData.Date.Value).ToUnixTimeSeconds()}:R>)");
        }

        var registrationCount = appointmentData.Participants.Count;
        var userIds = appointmentData.Participants
                                     .OrderBy(obj => obj.RegistrationTimeStamp)
                                     .Select(obj => obj.UserId)
                                     .ToList();

        AddUserFields(embedBuilder,
                      userIds.Take(appointmentData.ParticipantCount ?? userIds.Count),
                      isFirstField => GetParticipantTitle(isFirstField, registrationCount, appointmentData.ParticipantCount),
                      true);

        if (registrationCount > appointmentData.ParticipantCount)
        {
            AddUserFields(embedBuilder,
                          userIds.Skip(appointmentData.ParticipantCount.Value),
                          GetSubstitutesBenchTitle,
                          false);
        }

        return embedBuilder;
    }

    /// <summary>
    /// Add users in fields of ten
    /// </summary>
    /// <param name="embedBuilder">Embed builder</param>
    /// <param name="userIds">Discord ids of the users</param>
    /// <param name="getTitle">Function to get the title of a field, depending on whether it is the first field</param>
    /// <param name="isFirstFieldInline">Is the first field inline? The following fields always are.</param>
    private void AddUserFields(EmbedBuilder embedBuilder, IEnumerable<ulong> userIds, Func<bool, string> getTitle, bool isFirstFieldInline)
    {
        const int usersPerField = 10;

        var userCounter = 0;
        var usersBuilder = new StringBuilder();

        foreach (var userId in userIds)
        {
            var line = $"> {_discordClient.GetUser(userId).Mention}";

            if (userCounter > 0
                && userCounter % usersPerField == 0)
            {
                embedBuilder.AddField(getTitle(userCounter == usersPerField), usersBuilder.ToString(), isFirstFieldInline || userCounter != usersPerField);

                usersBuilder.Clear();
            }

            usersBuilder.AppendLine(line);
            userCounter++;
        }

        if (usersBuilder.Length == 0)
        {
            usersBuilder.Append(">  \u200b");
        }

        embedBuilder.AddField(getTitle(userCounter < usersPerField), usersBuilder.ToString(), isFirstFieldInline || userCounter > usersPerField);
    }

    /// <summary>
    /// Create the components
    /// </summary>
    /// <param name="appointmentId">Id of the appointment</param>
    /// <param name="serverId">Id of the server</param>
    /// <param name="threadId">Id of the thread</param>
    /// <returns>Component builder</returns>
    private ComponentBuilder CreateComponents(int appointmentId, ulong serverId, ulong? threadId)
    {
        var componentsBuilder = new ComponentBuilder();

        componentsBuilder.WithButton(LocalizationGroup.GetText("Join", "Join"),
                                     InteractivityService.GetPermanentCustomId("lfg", "join", appointmentId.ToString()),
                                     ButtonStyle.Secondary,
                                     DiscordEmoteService.GetCheckEmote(_discordClient));
        componentsBuilder.WithButton(LocalizationGroup.GetText("Leave", "Leave"),
                                     InteractivityService.GetPermanentCustomId("lfg", "leave", appointmentId.ToString()),
                                     ButtonStyle.Secondary,
                                     DiscordEmoteService.GetCrossEmote(_discordClient));

        if (threadId is not null)
        {
            componentsBuilder.WithButton(LocalizationGroup.GetText("Thread", "Thread"),
                                         style: ButtonStyle.Link,
                                         url: $"https://discord.com/channels/{serverId}/{threadId}/");
        }

        componentsBuilder.WithButton(null,
                                     InteractivityService.GetPermanentCustomId("lfg", "configuration", appointmentId.ToString()),
                                     ButtonStyle.Secondary,
                                     new Emoji("⚙️"));

        return componentsBuilder;
    }

    /// <summary>
    /// Get the title of the participant field
    /// </summary>
    /// <param name="isFirstField">Is it the first field?</param>
    /// <param name="registrations">Number of registrations</param>
    /// <param name="participantCount">Maximum number of participants</param>
    /// <returns>Title</returns>
    private string GetParticipantTitle(bool isFirstField, int registrations, int? participantCount)
    {
        string title;

        if (isFirstField)
        {
            title = LocalizationGroup.GetText("Participants", "Participants");

            if (participantCount != null)
            {
                title = $"{title} ({(registrations > participantCount.Value ? participantCount : registrations)}/{participantCount})";
            }
        }
        else
        {
            title = "\u200b";
        }

        return title;
    }

    /// <summary>
    /// Get the title of the participant field
    /// </summary>
    /// <param name="isFirstField">Is it the first field?</param>
    /// <returns>Title</returns>
    private string GetSubstitutesBenchTitle(bool isFirstField)
    {
        return isFirstField ? LocalizationGroup.GetText("SubstitutesBench", "Substitutes bench") : "\u200b";
    }

    #endregion // Methods
}