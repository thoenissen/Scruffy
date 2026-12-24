using System.IO;
using System.Threading;

using Amazon.S3;
using Amazon.S3.Model;

using Scruffy.Data.Enumerations.General;
using Scruffy.Services.Core;

namespace Scruffy.Services.GuildWars2.DpsReports;

/// <summary>
/// Cache of the detailed DPS reports in an S3-compatible storage. A problem with the storage is logged, but never reaches the caller.
/// </summary>
public class DpsReportCache
{
    #region Constants

    /// <summary>
    /// Name of the bucket
    /// </summary>
    private const string BucketName = "dps.report";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Default time limit of an access
    /// </summary>
    private static readonly TimeSpan _defaultTimeLimit = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Returns the shared storage client or <c>null</c> if there is none
    /// </summary>
    private readonly Func<IAmazonS3> _getClient;

    /// <summary>
    /// Time limit of an access, including the transfer of the content
    /// </summary>
    private readonly TimeSpan _timeLimit;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="getClient">Returns the shared storage client or <c>null</c> if there is none. It is called on every access, so that invalid settings are handled like any other storage problem.</param>
    /// <param name="timeLimit">Time limit of an access, 30 seconds by default</param>
    public DpsReportCache(Func<IAmazonS3> getClient, TimeSpan? timeLimit = null)
    {
        _getClient = getClient;
        _timeLimit = timeLimit ?? _defaultTimeLimit;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Get a report from the cache
    /// </summary>
    /// <typeparam name="T">Type of the report</typeparam>
    /// <param name="id">ID of the report</param>
    /// <param name="deserialize">Function to deserialize the JSON of the report</param>
    /// <returns>Report or <c>null</c> if it is not cached or could not be read</returns>
    public async Task<T> Get<T>(string id, Func<Stream, T> deserialize)
        where T : class
    {
        using (var timeout = new CancellationTokenSource(_timeLimit))
        {
            try
            {
                var client = _getClient();

                if (client == null)
                {
                    return null;
                }

                using (var response = await client.GetObjectAsync(BucketName, GetObjectName(id), timeout.Token).ConfigureAwait(false))
                {
                    using (var memoryStream = new MemoryStream())
                    {
                        await response.ResponseStream.CopyToAsync(memoryStream, timeout.Token).ConfigureAwait(false);

                        memoryStream.Position = 0;

                        return deserialize(memoryStream);
                    }
                }
            }
            catch (AmazonS3Exception ex) when (ex.ErrorCode == "NoSuchKey")
            {
                // The report is not cached yet. A missing bucket is also reported with the status 404, but it is an error.
            }
            catch (Exception ex)
            {
                LoggingService.AddServiceLogEntry(LogEntryLevel.Error, nameof(DpsReportCache), $"An error occurred while trying to get the detailed DPS report from cache for ID {id}.", GetTimeoutInformation(timeout), ex);
            }
        }

        return null;
    }

    /// <summary>
    /// Upload a report to the cache
    /// </summary>
    /// <param name="id">ID of the report</param>
    /// <param name="content">JSON of the report</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task Upload(string id, string content)
    {
        using (var timeout = new CancellationTokenSource(_timeLimit))
        {
            try
            {
                var client = _getClient();

                if (client == null)
                {
                    return;
                }

                using (var memoryStream = new MemoryStream(Encoding.UTF8.GetBytes(content)))
                {
                    var request = new PutObjectRequest
                                  {
                                      BucketName = BucketName,
                                      Key = GetObjectName(id),
                                      ContentType = "application/json",
                                      InputStream = memoryStream,

                                      // Not every S3-compatible server supports the AWS specific chunked encoding
                                      UseChunkEncoding = false
                                  };

                    await client.PutObjectAsync(request, timeout.Token).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                LoggingService.AddServiceLogEntry(LogEntryLevel.Error, nameof(DpsReportCache), $"An error occurred while trying to upload the detailed DPS report to cache for ID {id}.", GetTimeoutInformation(timeout), ex);
            }
        }
    }

    /// <summary>
    /// Get the name of the object which contains a report
    /// </summary>
    /// <param name="id">ID of the report</param>
    /// <returns>Object name</returns>
    private static string GetObjectName(string id)
    {
        return $"{id}.json";
    }

    /// <summary>
    /// Get additional information for the log, because the exception of a timeout only mentions a cancellation
    /// </summary>
    /// <param name="timeout">Timeout of the access</param>
    /// <returns>Additional information or <c>null</c> if the time limit has not been exceeded</returns>
    private string GetTimeoutInformation(CancellationTokenSource timeout)
    {
        return timeout.IsCancellationRequested
                   ? $"The time limit of {_timeLimit.TotalSeconds} seconds has been exceeded."
                   : null;
    }

    #endregion // Methods
}