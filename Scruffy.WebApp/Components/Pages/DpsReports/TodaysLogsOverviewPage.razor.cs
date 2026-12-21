using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using GW2EIDPSReport.DPSReportJsons;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Logging;

using Newtonsoft.Json;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.CoreData;
using Scruffy.Data.Enumerations.DpsReport;
using Scruffy.Services.Core.Extensions;
using Scruffy.Services.GuildWars2.DpsReports;
using Scruffy.WebApp.Components.Services.DpsReports;
using Scruffy.WebApp.Services;

namespace Scruffy.WebApp.Components.Pages.DpsReports;

/// <summary>
/// Today's reports
/// </summary>
[Authorize(Roles = "Member")]
public sealed partial class TodaysLogsOverviewPage : IAsyncDisposable
{
    #region Fields

    /// <summary>
    /// Flag indicating whether the page is currently loading
    /// </summary>
    private bool _isPageLoading;

    /// <summary>
    /// Are logs for today available?
    /// </summary>
    private DateTime? _logsDate;

    /// <summary>
    /// Guild Wars 2 account names of the user
    /// </summary>
    private List<string> _guildWarsAccountNames = [];

    /// <summary>
    /// Reports
    /// </summary>
    private List<DpsReport> _reports = [];

    /// <summary>
    /// Completion source for the load reports operation
    /// </summary>
    private CancellationTokenSource _cancellationTokenSource;

    /// <summary>
    /// Task for loading the reports asynchronously
    /// </summary>
    private Task _loadTask;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Authentication state provider
    /// </summary>
    [Inject]
    private AuthenticationStateProvider AuthenticationStateProvider { get; set; }

    /// <summary>
    /// Http client
    /// </summary>
    [Inject]
    private HttpClient HttpClient { get; set; }

    /// <summary>
    /// Processor for detailed DPS reports
    /// </summary>
    [Inject]
    private DpsReportProcessor DpsReportProcessor { get; set; }

    /// <summary>
    /// Logger
    /// </summary>
    [Inject]
    private ILogger<TodaysLogsOverviewPage> Logger { get; set; }

    /// <summary>
    /// Report generator
    /// </summary>
    [Inject]
    private DpsReportReportGenerator DpsReportReportGenerator { get; set; }

    /// <summary>
    /// Report visualizer
    /// </summary>
    [Inject]
    private DpsReportVisualizer DpsReportVisualizer { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Deserializes a page of uploads
    /// </summary>
    /// <param name="content">JSON content</param>
    /// <returns>Page of uploads</returns>
    private static DPSReportGetUploadsObject DeserializeUploads(string content)
    {
        return JsonConvert.DeserializeObject<DPSReportGetUploadsObject>(content,
                                                                        new JsonSerializerSettings
                                                                        {
                                                                            Error = (_, errorArgs) =>
                                                                                    {
                                                                                        // Sometimes 'foundUploads' is a bool and the deserialization to int? fails
                                                                                        if (errorArgs.ErrorContext.Path == "foundUploads")
                                                                                        {
                                                                                            errorArgs.ErrorContext.Handled = true;
                                                                                        }
                                                                                    }
                                                                        });
    }

    /// <summary>
    /// Loads the reports for today from dps.report
    /// </summary>
    /// <param name="token">Token</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LoadReports(CancellationToken token)
    {
        try
        {
            var authState = await AuthenticationStateProvider.GetAuthenticationStateAsync()
                                                             .ConfigureAwait(false);
            var nameIdentifier = authState.User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(nameIdentifier) == false
                && int.TryParse(nameIdentifier, out var userId))
            {
                using (var repository = RepositoryFactory.CreateInstance())
                {
                    var dpsReportToken = repository.GetRepository<UserRepository>()
                                                   .GetQuery()
                                                   .Where(user => user.Id == userId)
                                                   .Select(user => user.DpsReportUserToken)
                                                   .FirstOrDefault();

                    _guildWarsAccountNames = DpsReportReportGenerator.GetGuildWarsAccountNames(userId);
                    _reports = [];
                    _logsDate = null;

                    await LoadUploads(dpsReportToken, token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "An error occurred while loading today's DPS reports.");
        }

        _isPageLoading = false;

        await InvokeAsync(StateHasChanged).ConfigureAwait(false);
    }

    /// <summary>
    /// Loads all uploads of the most recent day page by page and adds them to the reports
    /// </summary>
    /// <param name="dpsReportToken">dps.report user token</param>
    /// <param name="token">Token</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LoadUploads(string dpsReportToken, CancellationToken token)
    {
        var page = 1;
        DPSReportGetUploadsObject uploads = null;

        do
        {
            var response = await HttpClient.GetAsync($"https://dps.report/getUploads?userToken={dpsReportToken}&page={page++}", token)
                                           .ConfigureAwait(false);

            if (response.IsSuccessStatusCode == false)
            {
                continue;
            }

            var content = await response.Content
                                        .ReadAsStringAsync(token)
                                        .ConfigureAwait(false);

            uploads = DeserializeUploads(content);

            if (uploads?.Uploads?.Length > 0
                && AddReports(uploads.Uploads) == false)
            {
                uploads = null;
            }
        }
        while (uploads?.Uploads?.Length > 0);
    }

    /// <summary>
    /// Adds the uploads of the most recent day to the reports and starts loading their additional data
    /// </summary>
    /// <param name="uploads">Uploads, starting with the most recent one</param>
    /// <returns><c>false</c> if an upload of an earlier day was reached</returns>
    private bool AddReports(DPSReportUploadObject[] uploads)
    {
        foreach (var upload in uploads)
        {
            var uploadTime = DateTimeOffset.FromUnixTimeSeconds(upload.UploadTime ?? 0);

            if (_logsDate == null)
            {
                _logsDate = uploadTime.Date;
            }
            else if (uploadTime < _logsDate)
            {
                return false;
            }

            var report = new DpsReport
                         {
                             MetaData = new MetaData
                                        {
                                            Id = upload.Id,
                                            IsSuccess = upload.Encounter?.Success == true,
                                            PermaLink = upload.Permalink,
                                            EncounterTime = DateTimeOffset.FromUnixTimeSeconds(upload.EncounterTime ?? 0).ToLocalTime(),
                                            Boss = upload.Encounter?.BossName ?? LocalizationGroup.GetText("Loading", "Loading..."),
                                            Duration = TimeSpan.FromSeconds(upload.Encounter?.Duration ?? 0)
                                        },
                             IsLoadingAdditionalData = true
                         };

            GetAdditionalDataAsync(report).Forget();

            _reports.Add(report);
        }

        return true;
    }

    /// <summary>
    /// Gets additional data for the report, like DPS, alacrity and quickness
    /// </summary>
    /// <param name="report">Report</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task GetAdditionalDataAsync(DpsReport report)
    {
        report.FullReport = await DpsReportProcessor.Get(report.MetaData.Id).ConfigureAwait(false);

        if (report.FullReport != null)
        {
            DpsReportReportGenerator.FillReportStatistics(report, _guildWarsAccountNames);
        }

        report.IsLoadingAdditionalData = false;

        await InvokeAsync(StateHasChanged).ConfigureAwait(false);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (_isPageLoading)
        {
            return;
        }

        _isPageLoading = true;

        _cancellationTokenSource?.Cancel();
        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = new CancellationTokenSource();

        _loadTask = LoadReports(_cancellationTokenSource.Token);
    }

    #endregion // ComponentBase

    #region IAsyncDisposable

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_cancellationTokenSource != null)
        {
            await _cancellationTokenSource.CancelAsync()
                                          .ConfigureAwait(false);
            _cancellationTokenSource.Dispose();
        }

        if (_loadTask != null)
        {
            await _loadTask.ConfigureAwait(false);
        }
    }

    #endregion // IAsyncDisposable
}