using System.Collections;
using System.Globalization;
using System.IO;

using Discord;
using Discord.WebSocket;

using Newtonsoft.Json;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Discord;
using Scruffy.Data.Entity.Repositories.Raid;
using Scruffy.Data.Enumerations.DpsReport;
using Scruffy.Data.Enumerations.General;
using Scruffy.Data.Enumerations.Raid;
using Scruffy.Data.Json.DpsReport;
using Scruffy.Data.Json.QuickChart;
using Scruffy.Data.Services.DpsReport;
using Scruffy.Services.Core;
using Scruffy.Services.Core.Localization;
using Scruffy.Services.Discord;
using Scruffy.Services.Discord.Interfaces;
using Scruffy.Services.GuildWars2.Data;
using Scruffy.Services.WebApi;

namespace Scruffy.Services.GuildWars2;

/// <summary>
/// Handling log commands
/// </summary>
public class LogCommandHandler : LocatedServiceBase
{
    #region Fields

    /// <summary>
    /// Formats for parsing an input date
    /// </summary>
    private static readonly string[] _dateFormats = ["dd.MM", "dd.MM.yyyy", "MM-dd", "yyyy-MM-dd"];

    /// <summary>
    /// Discord socket client
    /// </summary>
    private readonly DiscordSocketClient _client;

    /// <summary>
    /// Repository factory
    /// </summary>
    private readonly RepositoryFactory _repositoryFactory;

    /// <summary>
    /// DPS-Report connector
    /// </summary>
    private readonly DpsReportConnector _dpsReportConnector;

    /// <summary>
    /// QuickChart.io connector
    /// </summary>
    private readonly QuickChartConnector _quickChartConnector;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="localizationService">Localization service</param>
    /// <param name="client">The Discord client</param>
    /// <param name="repositoryFactory">Repository factory</param>
    /// <param name="dpsReportConnector">DPS-Report connector</param>
    /// <param name="quickChartConnector">QuickChart.io connector</param>
    public LogCommandHandler(LocalizationService localizationService,
                             DiscordSocketClient client,
                             RepositoryFactory repositoryFactory,
                             DpsReportConnector dpsReportConnector,
                             QuickChartConnector quickChartConnector)
        : base(localizationService)
    {
        _client = client;
        _repositoryFactory = repositoryFactory;
        _dpsReportConnector = dpsReportConnector;
        _quickChartConnector = quickChartConnector;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Web application URL
    /// </summary>
    private static string WebbAppUrl => field ??= ConfigurationService.GetEntry("SCRUFFY_WEBAPP_URL");

    /// <summary>
    /// String to display the success icon
    /// </summary>
    private string SuccessIcon => DiscordEmoteService.GetCheckEmote(_client).ToString();

    /// <summary>
    /// String to display the failure icon
    /// </summary>
    private string FailureIcon => DiscordEmoteService.GetCrossEmote(_client).ToString();

    #endregion // Properties

    #region Public methods

    /// <summary>
    /// Builds the sub title of a player group. It is indented with an en space (U+2002) and a four-per-em space (U+2005) instead of ASCII spaces.
    /// </summary>
    /// <param name="groupName">Name of the player group</param>
    /// <param name="isIndented">Whether the sub title is indented by an additional level</param>
    /// <returns>Sub title</returns>
    public static string BuildPlayerGroupTitle(string groupName, bool isIndented)
    {
        return $"{(isIndented ? "\u2002" : string.Empty)}\u2005└ {groupName}";
    }

    /// <summary>
    /// Check logs of a given user
    /// </summary>
    /// <param name="context">Context</param>
    /// <param name="user">User</param>
    /// <param name="count">Count</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task CheckLogs(IContextContainer context, IUser user, int count)
    {
        var account = _repositoryFactory.GetRepository<DiscordAccountRepository>()
                                        .GetQuery()
                                        .Where(obj => obj.Id == user.Id)
                                        .Select(obj => new
                                                       {
                                                           obj.User.GuildWarsAccounts.FirstOrDefault().Name,
                                                           obj.User.DpsReportUserToken
                                                       })
                                        .FirstOrDefault();

        if (string.IsNullOrWhiteSpace(account?.DpsReportUserToken))
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportTokenAdmin", "The are no DPS-Report user tokens assigned to the user account."))
                         .ConfigureAwait(false);

            return;
        }

        var uploads = await GetUploadsToCheck(account.DpsReportUserToken, count).ConfigureAwait(false);

        await Parallel.ForEachAsync(uploads,
                                    new ParallelOptions
                                    {
                                        MaxDegreeOfParallelism = 4
                                    },
                                    async (upload, _) => await CheckLogAvailability(upload).ConfigureAwait(false))
                      .ConfigureAwait(false);

        if (uploads.Count == 0)
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportUploads", "No DPS-Reports found!"))
                         .ConfigureAwait(false);

            return;
        }

        var paginator = new LogEmbedPaginator(() => new EmbedBuilder().WithColor(Color.Green)
                                                                      .WithAuthor($"{user.Username} - {account.Name}", user.GetAvatarUrl())
                                                                      .WithTitle(LocalizationGroup.GetText("DpsReportCheck", "DPS-Report check")));
        var fieldCounter = 0;

        foreach (var upload in uploads)
        {
            var line = $"└{(upload.IsValid ? DiscordEmoteService.GetCheckEmote(context.Client) : DiscordEmoteService.GetCrossEmote(context.Client))} {Format.Url(Path.GetFileName(upload.Permalink), upload.Permalink)}";

            if (paginator.AddLine($"#{fieldCounter}", line))
            {
                fieldCounter++;
            }
        }

        paginator.CompleteField($"#{fieldCounter}");

        foreach (var builder in paginator.Embeds)
        {
            await context.SendMessageAsync(embed: builder.Build())
                         .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Posts the logs of the given type + day
    /// </summary>
    /// <param name="context">Command context</param>
    /// <param name="type">Type</param>
    /// <param name="dayString">Day</param>
    /// <param name="summarize">Whether to summarize or output all logs</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task PostLogs(IContextContainer context, DpsReportType type, string dayString, bool summarize)
    {
        var account = _repositoryFactory.GetRepository<DiscordAccountRepository>()
                                        .GetQuery()
                                        .Where(obj => obj.Id == context.User.Id)
                                        .Select(obj => new
                                                       {
                                                           obj.User.GuildWarsAccounts.FirstOrDefault().Name,
                                                           obj.User.DpsReportUserToken
                                                       })
                                        .FirstOrDefault();

        var startDate = ParseStartDate(dayString);
        var endDate = startDate.AddDays(1);

        if (string.IsNullOrEmpty(account?.DpsReportUserToken) == false)
        {
            var uploads = await _dpsReportConnector.GetUploads(account.DpsReportUserToken,
                                                               startDate,
                                                               endDate,
                                                               filter: upload => (type == DpsReportType.All && _dpsReportConnector.GetReportType(upload.Encounter.BossId) != DpsReportType.Other)
                                                                                 || type == _dpsReportConnector.GetReportType(upload.Encounter.BossId))
                                                   .ToListAsync()
                                                   .ConfigureAwait(false);

            if (uploads.Count > 0)
            {
                var builder = new DpsReportEmbedBuilder();

                builder.WithColor(Color.Green)
                       .WithAuthor($"{context.User.Username} - {account.Name}", context.User.GetAvatarUrl())
                       .WithTitle(LocalizationGroup.GetFormattedText("DpsReportTitle", "Your reports from {0}", startDate.ToString("d", LocalizationGroup.CultureInfo)));

                await WriteReports(builder, uploads, summarize, type == DpsReportType.All).ConfigureAwait(false);

                await context.ReplyAsync(embed: builder.Build())
                             .ConfigureAwait(false);
            }
            else
            {
                await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportUploads", "No DPS-Reports found!"))
                             .ConfigureAwait(false);
            }
        }
        else
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportToken", "The are no DPS-Report user tokens assigned to your account."))
                         .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Posts the last <paramref name="count"/> of <paramref name="group"/> tries
    /// </summary>
    /// <param name="context">Command context</param>
    /// <param name="group">Group to search for</param>
    /// <param name="count">Max count logs to search</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task PostHistory(IContextContainer context, DpsReportGroupLegacy group, int count)
    {
        var account = _repositoryFactory.GetRepository<DiscordAccountRepository>()
                                        .GetQuery()
                                        .Where(obj => obj.Id == context.User.Id)
                                        .Select(obj => new
                                                       {
                                                           obj.User.GuildWarsAccounts.FirstOrDefault().Name,
                                                           obj.User.DpsReportUserToken
                                                       })
                                        .FirstOrDefault();

        if (string.IsNullOrEmpty(account?.DpsReportUserToken))
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportToken", "The are no DPS-Report user tokens assigned to your account."))
                         .ConfigureAwait(false);

            return;
        }

        var counts = new Dictionary<int, int>();

        var uploads = await _dpsReportConnector.GetUploads(account.DpsReportUserToken,
                                                           upload =>
                                                           {
                                                               if (upload.Encounter.Success && DpsReportAnalyzer.GetReportGroupByBossId(upload.Encounter.BossId) == group)
                                                               {
                                                                   counts.TryAdd(upload.Encounter.BossId, 0);
                                                                   ++counts[upload.Encounter.BossId];

                                                                   return true;
                                                               }

                                                               return false;
                                                           },
                                                           upload => counts.TryGetValue(upload.Encounter.BossId, out var value) && value > count)
                                               .ToListAsync()
                                               .ConfigureAwait(false);

        if (uploads.Count == 0)
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportUploads", "No DPS-Reports found!"))
                         .ConfigureAwait(false);

            return;
        }

        var successIcon = DiscordEmoteService.GetCheckEmote(_client).ToString();
        var builder = new DpsReportEmbedBuilder();

        builder.WithColor(Color.Green)
               .WithAuthor($"{context.User.Username} - {account.Name}", context.User.GetAvatarUrl())
               .WithTitle(LocalizationGroup.GetFormattedText("DpsReportHistory", "Your last {0} {1} {2} tries", count, successIcon, group.AsText()));

        async Task AddReportGroup(StringBuilder reports, string title, bool isUseEmptyTitle)
        {
            if (reports.Length + title.Length + builder.Length >= 5900)
            {
                await context.SendMessageAsync(embed: builder.Build())
                             .ConfigureAwait(false);

                builder = new DpsReportEmbedBuilder();

                builder.WithColor(Color.Green)
                       .WithAuthor($"{context.User.Username} - {account.Name}", context.User.GetAvatarUrl())
                       .WithTitle(LocalizationGroup.GetFormattedText("DpsReportHistory", "Your last {0} {1} {2} tries", count, successIcon, group.AsText()));

                isUseEmptyTitle = false;
            }

            builder.AddReportGroup(isUseEmptyTitle ? "\u200b" : title, reports.ToString(), isUseEmptyTitle == false);
        }

        foreach (var bossGroup in uploads.OrderBy(obj => _dpsReportConnector.GetSortValue(obj.Encounter.BossId))
                                         .GroupBy(obj => new
                                                         {
                                                             obj.Encounter.BossId,
                                                             obj.Encounter.Boss
                                                         }))
        {
            var title = $"{DiscordEmoteService.GetGuildEmote(_client, DpsReportAnalyzer.GetRaidBossIconId(bossGroup.Key.BossId))} {bossGroup.Key.Boss}";
            var reports = new StringBuilder();
            var isUseEmptyTitle = false;

            foreach (var upload in bossGroup.OrderByDescending(obj => obj.EncounterTime)
                                            .Take(count)
                                            .OrderBy(obj => obj.EncounterTime))
            {
                var line = $" └ {Format.Url($"{upload.EncounterTime:dd.MM} - {upload.Encounter.Duration:mm\\:ss} ⧉", upload.Permalink)}{Environment.NewLine}";

                if (line.Length + reports.Length >= 1024)
                {
                    await AddReportGroup(reports, title, isUseEmptyTitle).ConfigureAwait(false);

                    reports = new StringBuilder();

                    isUseEmptyTitle = true;
                }

                reports.Append(line);
            }

            await AddReportGroup(reports, title, isUseEmptyTitle).ConfigureAwait(false);
        }

        await context.SendMessageAsync(embed: builder.Build())
                     .ConfigureAwait(false);
    }

    /// <summary>
    /// Posts the last <paramref name="count"/> of <paramref name="group"/> tries as a chart
    /// </summary>
    /// <param name="context">Command context</param>
    /// <param name="group">Group to search for</param>
    /// <param name="count">Max count logs to search</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task PostChart(IContextContainer context, DpsReportGroupLegacy group, int count)
    {
        var account = _repositoryFactory.GetRepository<DiscordAccountRepository>()
                                        .GetQuery()
                                        .Where(obj => obj.Id == context.User.Id)
                                        .Select(obj => new
                                                       {
                                                           obj.User.GuildWarsAccounts.FirstOrDefault().Name,
                                                           obj.User.DpsReportUserToken
                                                       })
                                        .FirstOrDefault();

        if (string.IsNullOrEmpty(account?.DpsReportUserToken))
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportToken", "The are no DPS-Report user tokens assigned to your account."))
                         .ConfigureAwait(false);

            return;
        }

        var counts = new Dictionary<string, int>();

        var uploads = await _dpsReportConnector.GetUploads(account.DpsReportUserToken,
                                                           upload =>
                                                           {
                                                               if (upload.Encounter.Success
                                                                   && DpsReportAnalyzer.GetReportGroupByBossId(upload.Encounter.BossId) == group)
                                                               {
                                                                   if (counts.TryGetValue(upload.FightName, out var fightCount))
                                                                   {
                                                                       if (fightCount < count)
                                                                       {
                                                                           ++counts[upload.FightName];

                                                                           return true;
                                                                       }

                                                                       return false;
                                                                   }

                                                                   counts.Add(upload.FightName, 1);

                                                                   return true;
                                                               }

                                                               return false;
                                                           },
                                                           upload => counts.Count > 0 && counts.All(obj => obj.Value == count))
                                               .ToListAsync()
                                               .ConfigureAwait(false);

        if (uploads.Count == 0)
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportUploads", "No DPS-Reports found!"))
                         .ConfigureAwait(false);

            return;
        }

        foreach (var bossGroup in uploads.GroupBy(obj => obj.FightName))
        {
            var builder = new EmbedBuilder().WithAuthor($"{context.User.Username} - {account.Name}", context.User.GetAvatarUrl())
                                            .WithTitle(bossGroup.First().FightName)
                                            .WithColor(Color.Green)
                                            .WithImageUrl("attachment://chart.png");

            var chartConfiguration = new ChartConfigurationData
                                     {
                                         Type = "line",
                                         Data = new()
                                                {
                                                    DataSets = [
                                                                   new DataSet<int>
                                                                   {
                                                                       BackgroundColor = ["#316ed5"],
                                                                       BorderColor = "#274d85",
                                                                       Data = bossGroup.OrderBy(obj => obj.EncounterTime)
                                                                                       .Select(obj => obj.Encounter.CompDps)
                                                                                       .ToList()
                                                                   }
                                                               ],
                                                    Labels = bossGroup.OrderBy(obj => obj.EncounterTime)
                                                                      .Select(obj => obj.EncounterTime.ToString("d", LocalizationGroup.CultureInfo))
                                                                      .ToList()
                                                },
                                         Options = new OptionsCollection
                                                   {
                                                       Title = new TitleConfiguration
                                                               {
                                                                   Display = true,
                                                                   FontColor = "white",
                                                                   FontSize = 18,
                                                                   Text = LocalizationGroup.GetText("GroupDPS", "Group DPS")
                                                               },
                                                       Scales = new ScalesCollection
                                                                {
                                                                    XAxes = [
                                                                                new XAxis
                                                                                {
                                                                                    Ticks = new AxisTicks
                                                                                            {
                                                                                                FontColor = "#b3b3b3"
                                                                                            }
                                                                                }
                                                                            ],
                                                                    YAxes = [
                                                                                new YAxis
                                                                                {
                                                                                    Ticks = new AxisTicks
                                                                                            {
                                                                                                FontColor = "#b3b3b3"
                                                                                            }
                                                                                }
                                                                            ]
                                                                },
                                                       Plugins = new PluginsCollection
                                                                 {
                                                                     Legend = false
                                                                 }
                                                   }
                                     };

            var chartStream = await _quickChartConnector.GetChartAsStream(new ChartData
                                                                          {
                                                                              Width = 500,
                                                                              Height = 300,
                                                                              DevicePixelRatio = 1,
                                                                              BackgroundColor = "#262626",
                                                                              Format = "png",
                                                                              Config = JsonConvert.SerializeObject(chartConfiguration,
                                                                                                                   new JsonSerializerSettings
                                                                                                                   {
                                                                                                                       NullValueHandling = NullValueHandling.Ignore
                                                                                                                   })
                                                                          })
                                                        .ConfigureAwait(false);

            await using (chartStream.ConfigureAwait(false))
            {
                await context.SendMessageAsync(embed: builder.Build(), attachments: [new FileAttachment(chartStream, "chart.png")])
                             .ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Posts the golem logs of the given day
    /// </summary>
    /// <param name="context">Command context</param>
    /// <param name="dayString">Day</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task PostGolemLogs(IContextContainer context, string dayString)
    {
        var message = await context.DeferProcessing()
                                   .ConfigureAwait(false);

        var account = _repositoryFactory.GetRepository<DiscordAccountRepository>()
                                        .GetQuery()
                                        .Where(obj => obj.Id == context.User.Id)
                                        .Select(obj => new
                                                       {
                                                           obj.User.GuildWarsAccounts.FirstOrDefault().Name,
                                                           obj.User.DpsReportUserToken
                                                       })
                                        .FirstOrDefault();

        if (string.IsNullOrEmpty(account?.DpsReportUserToken))
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportToken", "The are no DPS-Report user tokens assigned to your account."))
                         .ConfigureAwait(false);

            return;
        }

        var startDate = ParseStartDate(dayString);
        var endDate = startDate.AddDays(1);

        var uploads = await _dpsReportConnector.GetUploads(account.DpsReportUserToken,
                                                           startDate,
                                                           endDate,
                                                           upload => DpsReportAnalyzer.GetReportGroupByBossId(upload.Encounter.BossId) == DpsReportGroupLegacy.TrainingArea)
                                               .ToListAsync()
                                               .ConfigureAwait(false);

        if (uploads.Count == 0)
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportUploads", "No DPS-Reports found!"))
                         .ConfigureAwait(false);

            return;
        }

        var paginator = new LogEmbedPaginator(() => new EmbedBuilder().WithColor(Color.Green)
                                                                      .WithAuthor($"{context.User.Username} - {account.Name}", context.User.GetAvatarUrl())
                                                                      .WithTitle(LocalizationGroup.GetFormattedText("DpsReportTitle", "Your reports from {0}", startDate.ToString("d", LocalizationGroup.CultureInfo))));

        foreach (var groupBySpec in uploads.GroupBy(upload => upload.Players.FirstOrDefault().Value?.EliteSpecialization))
        {
            var fieldName = $"{GuildWars2Helper.GetSpecializationEmote(groupBySpec.Key ?? 0)} {GuildWars2Helper.GetSpecializationName(groupBySpec.Key ?? 0)}";

            foreach (var upload in groupBySpec.OrderByDescending(obj => obj.UploadTime))
            {
                var line = $"└{(upload.Encounter.Success ? DiscordEmoteService.GetCheckEmote(context.Client) : DiscordEmoteService.GetCrossEmote(context.Client))} {Format.Url($"{upload.Encounter.Duration:mm\\:ss} - {upload.Encounter.CompDps.ToString("N0", LocalizationGroup.CultureInfo)} DPS ⧉", upload.Permalink)}";

                paginator.AddLine(fieldName, line);
            }

            paginator.CompleteField(fieldName);
        }

        foreach (var builder in paginator.Embeds)
        {
            await context.SendMessageAsync(embed: builder.Build())
                         .ConfigureAwait(false);
        }

        if (string.IsNullOrWhiteSpace(WebbAppUrl) == false)
        {
            var webAppEmbed = new EmbedBuilder().WithColor(Color.Green)
                                                .WithFooter("Scruffy", "https://cdn.discordapp.com/app-icons/838381119585648650/823930922cbe1e5a9fa8552ed4b2a392.png?size=64")
                                                .WithColor(Color.Green)
                                                .WithTimestamp(DateTime.Now)
                                                .WithDescription(LocalizationGroup.GetFormattedText("WebAppGolemHint",
                                                                                                    "Would you like more information about a log? Then check out the new [website]({0}).",
                                                                                                    $"{WebbAppUrl}/DpsReports/Today"));

            await context.SendMessageAsync(embed: webAppEmbed.Build())
                         .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Posts the guild raid summary of the raid appointments in a week
    /// </summary>
    /// <param name="context">Command context</param>
    /// <param name="dateOfWeek">Day of the raid week</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task PostGuildRaidSummary(IContextContainer context, string dateOfWeek)
    {
        var startOfWeek = ParseDay(dateOfWeek, out var startOfWeekDay)
                              ? startOfWeekDay.ToDateTime(TimeOnly.MinValue)
                              : DateTime.Today;

        // Go back to monday, the start of the week
        while (startOfWeek.DayOfWeek != DayOfWeek.Monday)
        {
            startOfWeek = startOfWeek.AddDays(-1);
        }

        startOfWeek = startOfWeek.Date;

        var endOfWeek = startOfWeek.AddDays(7);

        // Search for appointments this week
        var appointments = _repositoryFactory.GetRepository<RaidAppointmentRepository>()
                                             .GetQuery()
                                             .Where(obj => obj.TimeStamp > startOfWeek && obj.TimeStamp < endOfWeek)
                                             .Select(obj => new
                                                            {
                                                                obj.Id,
                                                                obj.TimeStamp
                                                            })
                                             .ToList();

        // Search for appointments of last week
        if (appointments.Count == 0)
        {
            endOfWeek = startOfWeek;
            startOfWeek = startOfWeek.AddDays(-7);

            appointments = _repositoryFactory.GetRepository<RaidAppointmentRepository>()
                                             .GetQuery()
                                             .Where(obj => obj.TimeStamp > startOfWeek && obj.TimeStamp < endOfWeek)
                                             .Select(obj => new
                                                            {
                                                                obj.Id,
                                                                obj.TimeStamp
                                                            })
                                             .ToList();
        }

        var tasks = appointments.ToDictionary(appointment => appointment.Id,
                                              appointment => GetLogsForGuildRaidDay(appointment.Id));

        var areAnyUploadsAvailable = false;
        var reportEmbeds = new List<Embed>();
        var knownGroups = new HashSet<PlayerGroup>();

        // Wait for the tasks in reverse, as more logs are on the first raid appointment
        foreach (var task in tasks.Reverse())
        {
            var uploads = await task.Value.ConfigureAwait(false);

            if (uploads.Any())
            {
                areAnyUploadsAvailable = true;

                var summaryBuilder = new DpsReportEmbedBuilder();

                summaryBuilder.WithColor(Color.DarkPurple)
                              .WithTitle($"{LocalizationGroup.GetText("DpsReportGuildRaidBossesTitle", "Bosses")} - {LocalizationGroup.CultureInfo.DateTimeFormat.GetDayName(appointments.First(obj => obj.Id == task.Key).TimeStamp.DayOfWeek)}");

                var groups = await WriteRaidSummary(summaryBuilder, uploads).ConfigureAwait(false);

                foreach (var group in groups)
                {
                    knownGroups.Add(group);
                }

                reportEmbeds.Insert(0, summaryBuilder.Build());
            }
        }

        if (areAnyUploadsAvailable == false)
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportUploads", "No DPS-Reports found!"))
                         .ConfigureAwait(false);

            return;
        }

        var week = $"{startOfWeek:dd.} - {startOfWeek.AddDays(6):dd.MM.yy}";
        var title = Format.Bold(LocalizationGroup.GetFormattedText("DpsReportGuildRaidSummaryTitle", "Guild Raid {0}", week));

        await context.ReplyAsync(text: title, embed: BuildStats(knownGroups))
                     .ConfigureAwait(false);

        foreach (var reportEmbed in reportEmbeds)
        {
            await SendReportEmbed(context, reportEmbed).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Export all logs since the given day
    /// </summary>
    /// <param name="context">Command context</param>
    /// <param name="sinceDayString">Since day</param>
    /// <param name="untilDayString">Until day</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task ExportLogs(IContextContainer context, string sinceDayString, string untilDayString)
    {
        await context.DeferProcessing()
                     .ConfigureAwait(false);

        var account = _repositoryFactory.GetRepository<DiscordAccountRepository>()
                                        .GetQuery()
                                        .Where(obj => obj.Id == context.User.Id)
                                        .Select(obj => new
                                                       {
                                                           obj.User.GuildWarsAccounts.FirstOrDefault().Name,
                                                           obj.User.DpsReportUserToken
                                                       })
                                        .FirstOrDefault();

        if (string.IsNullOrEmpty(account?.DpsReportUserToken) == false)
        {
            var startDate = ParseStartDate(sinceDayString);
            var endDate = ParseEndDate(untilDayString);

            var memoryStream = new MemoryStream();
            var writer = new StreamWriter(memoryStream);

            await using (memoryStream.ConfigureAwait(false))
            {
                await using (writer.ConfigureAwait(false))
                {
                    await foreach (var upload in _dpsReportConnector.GetUploads(account.DpsReportUserToken, startDate, endDate, skipEnhancement: true).ConfigureAwait(false))
                    {
                        await writer.WriteLineAsync(upload.Permalink).ConfigureAwait(false);
                    }

                    await writer.FlushAsync().ConfigureAwait(false);

                    if (memoryStream.Length > 0)
                    {
                        memoryStream.Position = 0;

                        await context.ReplyAsync(attachments: [new FileAttachment(memoryStream, "logs.txt")])
                                     .ConfigureAwait(false);
                    }
                    else
                    {
                        await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportUploads", "No DPS-Reports found!"))
                                     .ConfigureAwait(false);
                    }
                }
            }
        }
        else
        {
            await context.ReplyAsync(LocalizationGroup.GetText("NoDpsReportToken", "The are no DPS-Report user tokens assigned to your account."))
                         .ConfigureAwait(false);
        }
    }

    #endregion // Public methods

    #region Private methods

    /// <summary>
    /// Determines which kinds of tries the uploads of a boss contain
    /// </summary>
    /// <param name="group">Report group of the boss</param>
    /// <param name="uploads">Uploads of the boss</param>
    /// <returns>Whether there are normal tries and whether there are challenge mode tries. Fractals only have normal tries.</returns>
    private static (bool HasNormalTries, bool HasChallengeTries) GetTryModes(DpsReportGroupLegacy group, IEnumerable<Upload> uploads)
    {
        if (group.GetReportType() == DpsReportType.Fractal)
        {
            return (true, false);
        }

        return (uploads.Any(obj => obj.Encounter.IsChallengeMode == false),
                uploads.Any(obj => obj.Encounter.IsChallengeMode));
    }

    /// <summary>
    /// Reduces the logs of a summary to the three best tries, if there is no successful one
    /// </summary>
    /// <param name="uploads">Uploads with the remaining health</param>
    /// <param name="summarize">Whether to summarize the reports</param>
    /// <returns>Uploads to be written</returns>
    private static List<Tuple<Upload, double?>> FilterLogs(List<Tuple<Upload, double?>> uploads, bool summarize)
    {
        if (summarize == false
            || uploads.Any(obj => obj.Item1.Encounter.Success))
        {
            return uploads;
        }

        return uploads.OrderBy(obj => obj.Item2)
                      .Take(3)
                      .OrderByDescending(obj => obj.Item2)
                      .ToList();
    }

    /// <summary>
    /// Parses the day from the given dayString
    /// </summary>
    /// <param name="dayString">Day to parse</param>
    /// <param name="day">Date</param>
    /// <returns>Parsed day</returns>
    private bool ParseDay(string dayString, out DateOnly day)
    {
        if (string.IsNullOrWhiteSpace(dayString) == false)
        {
            return DateOnly.TryParseExact(dayString, _dateFormats, null, DateTimeStyles.None, out day);
        }

        day = default;

        return false;
    }

    /// <summary>
    /// Parses the day date time offset from the given dayString as the first second of the day
    /// </summary>
    /// <param name="dayString">Day to parse</param>
    /// <returns>Parsed date time offset</returns>
    private DateTimeOffset ParseStartDate(string dayString)
    {
        if (ParseDay(dayString, out var day) == false)
        {
            day = DateOnly.FromDateTime(DateTime.UtcNow);
        }

        return new DateTimeOffset(day.Year, day.Month, day.Day, 0, 0, 0, DateTimeOffset.Now.Offset);
    }

    /// <summary>
    /// Parses the day date time offset from the given dayString as the last second of the day
    /// </summary>
    /// <param name="dayString">Day to parse</param>
    /// <returns>Parsed date time offset</returns>
    private DateTimeOffset? ParseEndDate(string dayString)
    {
        if (string.IsNullOrEmpty(dayString) == false)
        {
            if (ParseDay(dayString, out var day) == false)
            {
                day = DateOnly.FromDateTime(DateTime.UtcNow);
            }

            return new DateTimeOffset(day.Year, day.Month, day.Day, 23, 59, 59, DateTimeOffset.Now.Offset);
        }

        return null;
    }

    /// <summary>
    /// Gets the most recent uploads to be checked
    /// </summary>
    /// <param name="token">DPS-report user token</param>
    /// <param name="count">Count of uploads at which no more uploads are requested</param>
    /// <returns>Uploads</returns>
    private async Task<List<UploadCheckData>> GetUploadsToCheck(string token, int count)
    {
        Page page;
        var pageCount = 0;
        var uploads = new List<UploadCheckData>();
        var currentPage = 1;

        do
        {
            page = await _dpsReportConnector.GetUploads(token, currentPage++)
                                            .ConfigureAwait(false);

            if (page?.Uploads?.Count > 0)
            {
                if (page.Pages > 0)
                {
                    pageCount = page.Pages;
                }

                // At least one upload is added, even if the count is not positive
                foreach (var upload in page.Uploads.Take(Math.Max(1, count - uploads.Count)))
                {
                    uploads.Add(new UploadCheckData
                                {
                                    Id = upload.Id,
                                    Permalink = upload.Permalink
                                });
                }
            }
        }
        while (page?.Uploads != null
               && (pageCount == 0 || currentPage <= pageCount)
               && uploads.Count < count);

        return uploads;
    }

    /// <summary>
    /// Checks whether the log of the upload is available
    /// </summary>
    /// <param name="upload">Upload</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task CheckLogAvailability(UploadCheckData upload)
    {
        try
        {
            if (await _dpsReportConnector.GetLog(upload.Id).ConfigureAwait(false) != null)
            {
                upload.IsValid = true;
            }
        }
        catch (Exception ex)
        {
            LoggingService.AddServiceLogEntry(LogEntryLevel.Warning, nameof(LogCommandHandler), "CheckLogs", "Error checking log availability", $"UploadId: {upload.Id}", ex);
        }
    }

    /// <summary>
    /// Sends the embed of a raid day, split into several messages if it is too long
    /// </summary>
    /// <param name="context">Command context</param>
    /// <param name="reportEmbed">Embed</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SendReportEmbed(IContextContainer context, Embed reportEmbed)
    {
        if (reportEmbed.Length < 6000)
        {
            await context.Channel
                         .SendMessageAsync(embed: reportEmbed)
                         .ConfigureAwait(false);

            return;
        }

        var currentEmbed = new EmbedBuilder().WithTitle(reportEmbed.Title)
                                             .WithColor(reportEmbed.Color ?? Color.Green);

        foreach (var field in reportEmbed.Fields)
        {
            if (field.Name.Length + field.Value.Length + currentEmbed.Length >= 6000)
            {
                await context.Channel
                             .SendMessageAsync(embed: currentEmbed.Build())
                             .ConfigureAwait(false);

                currentEmbed = new EmbedBuilder().WithTitle(reportEmbed.Title)
                                                 .WithColor(reportEmbed.Color ?? Color.Green);
            }

            currentEmbed.AddField(field.Name, field.Value, field.Inline);
        }

        await context.Channel
                     .SendMessageAsync(embed: currentEmbed.Build())
                     .ConfigureAwait(false);
    }

    /// <summary>
    /// Adds the given DPS reports to the given embed builder
    /// </summary>
    /// <param name="builder">Embed builder</param>
    /// <param name="uploads">DPS report uploads</param>
    /// <param name="summarize">Whether to summarize or output all logs</param>
    /// <param name="addSubTitles">Whether sub titles should be added</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task WriteReports(DpsReportEmbedBuilder builder, IEnumerable<Upload> uploads, bool summarize, bool addSubTitles)
    {
        var knownGroups = new HashSet<PlayerGroup>();

        var typeGroups = uploads.OrderBy(obj => _dpsReportConnector.GetSortValue(obj.Encounter.BossId))
                                .ThenBy(obj => obj.EncounterTime)
                                .GroupBy(obj => DpsReportAnalyzer.GetReportGroupByBossId(obj.Encounter.BossId).GetReportType())
                                .ToList();

        addSubTitles &= typeGroups.Count > 1;

        foreach (var typeGroup in typeGroups)
        {
            if (addSubTitles)
            {
                builder.AddSubTitle($"> {Format.Bold($"{typeGroup.Key}s")}");
            }

            foreach (var reportGroup in typeGroup.GroupBy(obj => DpsReportAnalyzer.GetReportGroupByBossId(obj.Encounter.BossId)))
            {
                await WriteReportGroup(builder, reportGroup, knownGroups, summarize).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Adds the DPS reports of a report group to the given embed builder
    /// </summary>
    /// <param name="builder">Embed builder</param>
    /// <param name="reportGroup">DPS report uploads of the group</param>
    /// <param name="knownGroups">Previously known groups</param>
    /// <param name="summarize">Whether to summarize or output all logs</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task WriteReportGroup(DpsReportEmbedBuilder builder, IGrouping<DpsReportGroupLegacy, Upload> reportGroup, HashSet<PlayerGroup> knownGroups, bool summarize)
    {
        var hasMultipleGroups = GroupUploads(knownGroups, reportGroup, false).Count() > 1;
        var reports = new StringBuilder();

        foreach (var bossGroup in reportGroup.GroupBy(obj => new
                                                             {
                                                                 obj.Encounter.BossId,
                                                                 obj.Encounter.Boss
                                                             }))
        {
            // Start a new field, when we don't have enough space for some logs
            if (reports.Length > 768)
            {
                builder.AddReportGroup(reportGroup.Key, reports.ToString());
                reports.Clear();
            }

            var (hasNormalTries, hasChallengeTries) = GetTryModes(reportGroup.Key, bossGroup);

            foreach (var boss in bossGroup.GroupBy(obj => obj.Encounter.IsChallengeMode)
                                          .OrderBy(obj => obj.Key)
                                          .Select(obj => obj.ToList()))
            {
                var title = BuildTitle(boss, summarize, hasNormalTries, hasChallengeTries);

                reports.AppendLine(title);

                foreach (var groupUploads in GroupUploads(knownGroups, boss, false))
                {
                    if (hasMultipleGroups)
                    {
                        WritePlayerGroupTitle(reports, groupUploads.Key, groupUploads.Value, summarize, hasNormalTries, hasChallengeTries);
                    }

                    await WriteBossLogs(builder, reports, reportGroup.Key.AsText(), title, groupUploads.Value, summarize, hasNormalTries, hasChallengeTries).ConfigureAwait(false);
                }
            }
        }

        builder.AddReportGroup(reportGroup.Key, reports.ToString());
    }

    /// <summary>
    /// Writes a player group as a sub title
    /// </summary>
    /// <param name="reports">Field string builder</param>
    /// <param name="group">Player group</param>
    /// <param name="uploads">Uploads of the player group</param>
    /// <param name="summarize">Whether to summarize the reports</param>
    /// <param name="hasNormalTries">Whether there are normal tries</param>
    /// <param name="hasChallengeTries">Whether there are challenge mode tries</param>
    private void WritePlayerGroupTitle(StringBuilder reports, PlayerGroup group, List<Upload> uploads, bool summarize, bool hasNormalTries, bool hasChallengeTries)
    {
        reports.Append(BuildPlayerGroupTitle(LocalizationGroup.GetFormattedText("DpsReportPlayerGroup", "Group {0}", group.Id), hasChallengeTries));

        WriteFails(reports, uploads, summarize, hasNormalTries, hasChallengeTries);

        reports.AppendLine();
    }

    /// <summary>
    /// Writes the logs of a boss, enriched with the remaining health
    /// </summary>
    /// <param name="builder">Embed builder</param>
    /// <param name="reports">Field string builder</param>
    /// <param name="fieldTitle">Title of the current field</param>
    /// <param name="title">Title of the current boss</param>
    /// <param name="uploads">Uploads</param>
    /// <param name="summarize">Whether to summarize the reports</param>
    /// <param name="hasNormalTries">Whether there are normal tries</param>
    /// <param name="hasChallengeTries">Whether there are challenge mode tries</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task WriteBossLogs(DpsReportEmbedBuilder builder, StringBuilder reports, string fieldTitle, string title, List<Upload> uploads, bool summarize, bool hasNormalTries, bool hasChallengeTries)
    {
        var hasSuccessTry = summarize
                            && uploads.Any(obj => obj.Encounter.Success);

        var fullLogs = await LoadRemainingHealths(uploads, upload => hasSuccessTry && upload.Encounter.Success == false).ConfigureAwait(false);

        WriteLogs(builder, reports, fieldTitle, title, fullLogs, summarize, hasNormalTries, hasChallengeTries);
    }

    /// <summary>
    /// Retrieves DPS reports for the given appointment
    /// </summary>
    /// <param name="appointmentId">ID of the appointment</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task<List<Upload>> GetLogsForGuildRaidDay(long appointmentId)
    {
        var appointment = _repositoryFactory.GetRepository<RaidAppointmentRepository>()
                                            .GetQuery()
                                            .Where(obj => obj.Id == appointmentId)
                                            .Select(obj => new
                                                           {
                                                               StartTime = obj.TimeStamp,
                                                               Tokens = obj.RaidRegistrations
                                                                           .Where(obj2 => obj2.State == RegistrationState.Played
                                                                                          && obj2.User.DpsReportUserToken != null)
                                                                           .Select(obj2 => obj2.User.DpsReportUserToken)
                                                           })
                                            .FirstOrDefault();

        if (appointment != null)
        {
            var startDate = new DateTimeOffset(appointment.StartTime, DateTimeOffset.Now.Offset).AddMinutes(-15);
            var endDate = startDate.AddHours(3).AddMinutes(30);

            var result = new HashSet<Upload>();

            foreach (var token in appointment.Tokens)
            {
                await foreach (var upload in _dpsReportConnector.GetUploads(token, startDate, endDate, filter: upload => _dpsReportConnector.GetReportType(upload.Encounter.BossId) == DpsReportType.Raid).ConfigureAwait(false))
                {
                    result.Add(upload);
                }
            }

            return result.ToList();
        }

        return [];
    }

    /// <summary>
    /// Adds the given DPS reports to the given embed builder
    /// </summary>
    /// <param name="builder">Embed Builder</param>
    /// <param name="uploads">DPS report uploads</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task<HashSet<PlayerGroup>> WriteRaidSummary(DpsReportEmbedBuilder builder, IEnumerable<Upload> uploads)
    {
        var knownGroups = new HashSet<PlayerGroup>();
        var hasMultipleGroups = false;

        foreach (var typeGroup in uploads.OrderBy(obj => _dpsReportConnector.GetSortValue(obj.Encounter.BossId))
                                         .ThenBy(obj => obj.EncounterTime)
                                         .GroupBy(obj => DpsReportAnalyzer.GetReportGroupByBossId(obj.Encounter.BossId).GetReportType()))
        {
            foreach (var reportGroup in typeGroup.GroupBy(obj => DpsReportAnalyzer.GetReportGroupByBossId(obj.Encounter.BossId)))
            {
                var groupedUploads = GroupUploads(knownGroups, reportGroup, true).ToList();

                if (hasMultipleGroups == false)
                {
                    hasMultipleGroups = groupedUploads.Count > 1;
                }

                Parallel.ForEach(groupedUploads,
                                 uploadGroup =>
                                 {
                                     foreach (var upload in uploadGroup.Value)
                                     {
                                         uploadGroup.Key.Stats?.AddEncounter(upload);
                                     }
                                 });

                foreach (var groupUploads in groupedUploads)
                {
                    await WriteRaidGroupSummary(builder, reportGroup.Key, groupUploads.Key, groupUploads.Value, hasMultipleGroups).ConfigureAwait(false);
                }
            }
        }

        return knownGroups;
    }

    /// <summary>
    /// Adds the DPS reports of a player group to the given embed builder
    /// </summary>
    /// <param name="builder">Embed Builder</param>
    /// <param name="reportGroup">Report group</param>
    /// <param name="playerGroup">Player group</param>
    /// <param name="uploads">DPS report uploads of the player group</param>
    /// <param name="hasMultipleGroups">Whether there are multiple player groups</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task WriteRaidGroupSummary(DpsReportEmbedBuilder builder, DpsReportGroupLegacy reportGroup, PlayerGroup playerGroup, List<Upload> uploads, bool hasMultipleGroups)
    {
        var fieldTitle = reportGroup.AsText();

        if (hasMultipleGroups)
        {
            fieldTitle += Environment.NewLine + BuildPlayerGroupTitle(LocalizationGroup.GetFormattedText("DpsReportPlayerGroup", "Group {0}", playerGroup.Id), false);
        }

        var reports = new StringBuilder();

        foreach (var bossGroup in uploads.GroupBy(obj => new
                                                         {
                                                             obj.Encounter.BossId,
                                                             obj.Encounter.Boss
                                                         }))
        {
            // Start a new field, when we don't have enough space for some logs
            if (reports.Length > 896)
            {
                builder.AddReportGroup(fieldTitle, reports.ToString(), true);
                reports.Clear();
            }

            var (hasNormalTries, hasChallengeTries) = GetTryModes(reportGroup, bossGroup);

            foreach (var boss in bossGroup.GroupBy(obj => obj.Encounter.IsChallengeMode)
                                          .OrderBy(obj => obj.Key)
                                          .Select(obj => obj.ToList()))
            {
                var title = BuildTitle(boss, true, hasNormalTries, hasChallengeTries);

                reports.AppendLine(title);

                await WriteBossLogs(builder, reports, fieldTitle, title, boss, true, hasNormalTries, hasChallengeTries).ConfigureAwait(false);
            }
        }

        builder.AddReportGroup(fieldTitle, reports.ToString(), true);
    }

    /// <summary>
    /// Groups the given uploads, using the given known groups.
    /// Adds new groups, if they don't exist
    /// </summary>
    /// <param name="knownGroups">Previously known groups</param>
    /// <param name="uploads">Uploads</param>
    /// <param name="withStats">Whether to add stats to the groups</param>
    /// <returns>An <see cref="IEnumerable"/> representing the grouped uploads</returns>
    private IEnumerable<KeyValuePair<PlayerGroup, List<Upload>>> GroupUploads(HashSet<PlayerGroup> knownGroups, IEnumerable<Upload> uploads, bool withStats)
    {
        var result = new Dictionary<PlayerGroup, List<Upload>>();

        foreach (var upload in uploads)
        {
            var date = DateOnly.FromDateTime(upload.EncounterTime);
            var group = new PlayerGroup(knownGroups.Count + 1, date, upload.Group, withStats);

            // Use the known group, to keep consistent group numbering
            if (knownGroups.TryGetValue(group, out var foundGroup))
            {
                group = foundGroup;
            }
            else
            {
                knownGroups.Add(group);
            }

            if (result.TryGetValue(group, out var uploadsOfGroup) == false)
            {
                uploadsOfGroup = [];

                result.Add(group, uploadsOfGroup);
            }

            uploadsOfGroup.Add(upload);
        }

        return result.OrderBy(obj => obj.Key.Id);
    }

    /// <summary>
    /// Loads remaining healths in parallel for given uploads
    /// </summary>
    /// <param name="uploads">The uploads to get the logs for</param>
    /// <param name="shouldSkip">A function to determine whether a upload should be skipped</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task<List<Tuple<Upload, double?>>> LoadRemainingHealths(List<Upload> uploads, Func<Upload, bool> shouldSkip)
    {
        var logs = uploads.Where(upload => shouldSkip(upload) == false
                                           && upload.Encounter.Success == false
                                           && upload.Encounter.JsonAvailable)
                          .ToDictionary(upload => upload.Id, upload => _dpsReportConnector.GetLog(upload.Id));

        var result = new List<Tuple<Upload, double?>>();

        foreach (var upload in uploads)
        {
            if (shouldSkip(upload) == false)
            {
                if (upload.Encounter.Success == false
                    && upload.Encounter.JsonAvailable)
                {
                    var log = await logs[upload.Id].ConfigureAwait(false);

                    result.Add(new Tuple<Upload, double?>(upload, log?.RemainingTotalHealth));
                }
                else
                {
                    result.Add(new Tuple<Upload, double?>(upload, null));
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Builds title for the given uploads
    /// </summary>
    /// <param name="uploads">Uploads</param>
    /// <param name="summarize">Whether to summarize the reports</param>
    /// <param name="hasNormalTries">Whether there are normal tries</param>
    /// <param name="hasChallengeTries">Whether there are challenge mode tries</param>
    /// <returns>Title for the given uploads</returns>
    private string BuildTitle(List<Upload> uploads, bool summarize, bool hasNormalTries, bool hasChallengeTries)
    {
        var encounter = uploads.First().Encounter;
        var isFractal = _dpsReportConnector.GetReportType(encounter.BossId) == DpsReportType.Fractal;
        var title = new StringBuilder();

        if (encounter.IsChallengeMode == false
            || isFractal
            || hasNormalTries == false)
        {
            title.Append(DiscordEmoteService.GetGuildEmote(_client, DpsReportAnalyzer.GetRaidBossIconId(encounter.BossId)));
            title.Append(' ');
            title.Append(encounter.Boss);
        }

        if (isFractal == false
            && encounter.IsChallengeMode)
        {
            if (hasNormalTries == false)
            {
                title.Append(" CM");
            }
            else
            {
                if (encounter.IsChallengeMode == false)
                {
                    title.AppendLine();
                }

                title.Append(" └ CM");
            }
        }

        WriteFails(title, uploads, summarize, hasNormalTries, hasChallengeTries);

        return title.ToString();
    }

    /// <summary>
    /// Writes the fails from the given uploads to the given builder
    /// </summary>
    /// <param name="builder">String builder</param>
    /// <param name="uploads">Uploads</param>
    /// <param name="summarize">Whether to summarize the reports</param>
    /// <param name="hasNormalTries">Whether there are normal tries</param>
    /// <param name="hasChallengeTries">Whether there are challenge mode tries</param>
    private void WriteFails(StringBuilder builder, List<Upload> uploads, bool summarize, bool hasNormalTries, bool hasChallengeTries)
    {
        if (summarize)
        {
            var fails = BuildFailsText(uploads);

            if (string.IsNullOrEmpty(fails) == false)
            {
                builder.AppendLine();

                if (hasNormalTries && hasChallengeTries)
                {
                    builder.Append(' ');
                }

                builder.Append(fails);
            }
        }
    }

    /// <summary>
    /// Returns a text how many tries where made in the given uploads
    /// </summary>
    /// <param name="uploads">The uploads to determine the try count</param>
    /// <returns>Text how many tries were made, or null on first try</returns>
    private string BuildFailsText(List<Upload> uploads)
    {
        var fails = uploads.Where(obj => obj.Encounter.Success == false)
                           .ToList();

        var failCount = fails.Count;

        if (failCount > 0 && uploads.Any(obj => obj.Encounter.Success))
        {
            var totalDuration = TimeSpan.FromSeconds(fails.Select(obj => obj.Encounter.Duration.TotalSeconds).Sum());
            var result = new StringBuilder();

            result.Append(" │ ");
            result.Append(FailureIcon);
            result.Append(" (");
            result.Append(failCount);
            result.Append("x)");
            result.Append(" - ");
            result.Append(totalDuration.ToString(totalDuration.TotalHours > 1.0 ? @"hh\:mm\:ss" : @"mm\:ss"));

            return result.ToString();
        }

        return string.Empty;
    }

    /// <summary>
    /// Writes the given logs to the given field string builder
    /// </summary>
    /// <param name="builder">Embed builder</param>
    /// <param name="reports">Field string builder</param>
    /// <param name="fieldTitle">Title of the current field</param>
    /// <param name="title">Title of the current boss</param>
    /// <param name="uploads">Uploads</param>
    /// <param name="summarize">Whether to summarize the reports</param>
    /// <param name="hasNormalTries">Whether there are normal tries</param>
    /// <param name="hasChallengeTries">Whether there are challenge mode tries</param>
    private void WriteLogs(DpsReportEmbedBuilder builder, StringBuilder reports, string fieldTitle, string title, List<Tuple<Upload, double?>> uploads, bool summarize, bool hasNormalTries, bool hasChallengeTries)
    {
        foreach (var (upload, remainingHealth) in FilterLogs(uploads, summarize))
        {
            var duration = upload.Encounter.Duration.ToString(@"mm\:ss");
            var percentage = remainingHealth != null
                                 ? $" {Math.Round(remainingHealth.Value)}% -"
                                 : string.Empty;
            var line = $"{(hasNormalTries && hasChallengeTries ? " " : string.Empty)} └ {(upload.Encounter.Success ? SuccessIcon : FailureIcon)}{percentage} {Format.Url($"{duration} ⧉", upload.Permalink)}";

            // Start a new field, when we would reach the character limit
            if (reports.Length + line.Length > 1024)
            {
                builder.AddReportGroup(fieldTitle, reports.ToString(), true);
                reports.Clear();

                if (upload.Encounter.IsChallengeMode || hasNormalTries == false)
                {
                    reports.Append(DiscordEmoteService.GetGuildEmote(_client, DpsReportAnalyzer.GetRaidBossIconId(upload.Encounter.BossId)));
                    reports.Append(' ');
                    reports.Append(upload.Encounter.Boss);
                    reports.AppendLine();
                }

                reports.AppendLine(title);
            }

            reports.AppendLine(line);
        }
    }

    /// <summary>
    /// Builds an embed of the stats from the given groups
    /// </summary>
    /// <param name="knownGroups">All known groups</param>
    /// <returns>Embed representing the group stats</returns>
    private Embed BuildStats(HashSet<PlayerGroup> knownGroups)
    {
        var dpsIcon = DiscordEmoteService.GetDamageDealerEmote(_client).ToString();
        var builder = new DpsReportEmbedBuilder();

        builder.WithColor(new Color(160, 132, 23))
               .WithTitle(LocalizationGroup.GetText("DpsReportGuildRaidStatsTitle", "Stats"));

        foreach (var groups in knownGroups.OrderBy(obj => obj.Date).GroupBy(obj => obj.Date))
        {
            var hasMultipleGroups = groups.Count() > 1;

            foreach (var group in groups)
            {
                var title = new StringBuilder();

                title.Append(Format.Bold(LocalizationGroup.CultureInfo.DateTimeFormat.GetDayName(groups.Key.DayOfWeek)));

                if (hasMultipleGroups)
                {
                    title.Append(" - ");
                    title.Append(LocalizationGroup.GetFormattedText("DpsReportPlayerGroup", "Group {0}", group.Id));
                }

                var content = new StringBuilder();

                content.Append("└ ");
                content.Append(LocalizationGroup.GetFormattedText("DpsReportEncounterStat", "{0} Encounter", group.Stats.SuccessfulEncounters));
                content.AppendLine();

                content.Append("└ ");
                content.Append("Ø ");
                content.Append(group.Stats.AverageDPS.ToString("n0", LocalizationGroup.CultureInfo.NumberFormat));
                content.Append(' ');
                content.Append(dpsIcon);
                content.AppendLine();

                content.Append("└ ");
                content.Append(LocalizationGroup.GetFormattedText("DpsReportFightDurationStat", "{0} in {1} fights", group.Stats.FailedEncounterTotalTime.ToString(group.Stats.FailedEncounterTotalTime.TotalHours > 1.0 ? @"hh\:mm\:ss" : @"mm\:ss"), FailureIcon));
                content.AppendLine();

                content.Append("└ ");
                content.Append(LocalizationGroup.GetFormattedText("DpsReportFightDurationStat", "{0} in {1} fights", group.Stats.SuccessfulEncounterTotalTime.ToString(group.Stats.SuccessfulEncounterTotalTime.TotalHours > 1.0 ? @"hh\:mm\:ss" : @"mm\:ss"), SuccessIcon));
                content.AppendLine();

                content.Append("└ ");
                content.Append(group.Stats.FirstEncounterTime.ToLocalTime().ToString("HH:mm"));
                content.Append(" - ");
                content.Append(group.Stats.LastEncounterTime.ToLocalTime().ToString("HH:mm"));
                content.Append(' ');
                content.Append("\uD83D\uDD57");
                content.AppendLine();

                builder.AddReportGroup(title.ToString(), content.ToString(), true);
            }
        }

        return builder.Build();
    }

    #endregion // Private methods
}