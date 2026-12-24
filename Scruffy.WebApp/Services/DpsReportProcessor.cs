using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

using GW2EIJSON;

using Microsoft.Extensions.Logging;

using Scruffy.Services.GuildWars2.DpsReports;
using Scruffy.WebApp.Services.Data;

namespace Scruffy.WebApp.Services;

/// <summary>
/// Processes requests for detailed DPS reports from dps.report
/// </summary>
public sealed class DpsReportProcessor : IAsyncDisposable
{
    #region Fields

    /// <summary>
    /// HTTP client factory to create clients for requests
    /// </summary>
    private readonly IHttpClientFactory _httpClientFactory;

    /// <summary>
    /// Cache of the detailed reports
    /// </summary>
    private readonly DpsReportCache _cache;

    /// <summary>
    /// Logger for logging
    /// </summary>
    private readonly ILogger<DpsReportProcessor> _logger;

    /// <summary>
    /// Channel for processing detailed DPS report requests
    /// </summary>
    private readonly Channel<DetailedDpsReportRequest> _channel;

    /// <summary>
    /// Tasks for processing requests concurrently
    /// </summary>
    private readonly Task[] _processorTask;

    /// <summary>
    /// Cancellation token source to cancel processing tasks
    /// </summary>
    private readonly CancellationTokenSource _tokenSource;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="httpClientFactory">HTTP client factory to create clients for requests</param>
    /// <param name="logger">Logger for logging</param>
    /// <param name="cache">Cache of the detailed reports</param>
    public DpsReportProcessor(IHttpClientFactory httpClientFactory, ILogger<DpsReportProcessor> logger, DpsReportCache cache)
    {
        _httpClientFactory = httpClientFactory;
        _cache = cache;
        _logger = logger;
        _channel = Channel.CreateUnbounded<DetailedDpsReportRequest>();
        _tokenSource = new CancellationTokenSource();

        _processorTask = new Task[Environment.ProcessorCount];

        for (var processorIndex = 0; processorIndex < _processorTask.Length; processorIndex++)
        {
            _processorTask[processorIndex] = ProcessRequestsAsync();
        }
    }

    #endregion // Constructor

    #region Public methods

    /// <summary>
    /// Gets a detailed DPS report by its ID
    /// </summary>
    /// <param name="id">ID</param>
    /// <returns>Json log</returns>
    public Task<JsonLog> Get(string id)
    {
        var request = new DetailedDpsReportRequest
                      {
                          Id = id,
                          Report = new TaskCompletionSource<JsonLog>(TaskCreationOptions.RunContinuationsAsynchronously)
                      };

        _channel.Writer.TryWrite(request);

        return request.Report.Task;
    }

    #endregion // Public methods

    #region Private methods

    /// <summary>
    /// Processes requests for detailed DPS reports asynchronously
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ProcessRequestsAsync()
    {
        var token = _tokenSource.Token;

        while (token.IsCancellationRequested == false)
        {
            try
            {
                var request = await _channel.Reader.ReadAsync(token).ConfigureAwait(false);

                await ProcessRequest(request).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while processing a detailed DPS report request.");
            }
        }
    }

    /// <summary>
    /// Processes a single detailed DPS report request
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ProcessRequest(DetailedDpsReportRequest request)
    {
        var log = await _cache.Get(request.Id, stream => JsonSerializer.Deserialize(stream, JsonLogSerializerContext.Default.JsonLog))
                              .ConfigureAwait(false);

        if (log == null)
        {
            await GetFromDpsReport(request).ConfigureAwait(false);
        }
        else
        {
            request.Report.SetResult(log);
        }
    }

    /// <summary>
    /// Gets a detailed DPS report from dps.report by its ID
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task GetFromDpsReport(DetailedDpsReportRequest request)
    {
        using (var client = _httpClientFactory.CreateClient())
        {
            var response = await client.GetAsync($"https://dps.report/getJson?id={request.Id}").ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content
                                            .ReadAsStringAsync()
                                            .ConfigureAwait(false);

                var log = JsonSerializer.Deserialize(content, JsonLogSerializerContext.Default.JsonLog);

                request.Report.SetResult(log);

                await _cache.Upload(request.Id, content).ConfigureAwait(false);
            }
            else
            {
                request.Report.SetResult(null);
            }
        }
    }

    #endregion // Private methods

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _tokenSource?.Dispose();

        await Task.WhenAll(_processorTask).ConfigureAwait(false);
    }

    #endregion // IAsyncDisposable
}