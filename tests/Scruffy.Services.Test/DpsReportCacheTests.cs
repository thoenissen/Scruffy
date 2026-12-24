using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

using Amazon.S3;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.Core;
using Scruffy.Services.GuildWars2.DpsReports;
using Scruffy.Services.WebApi;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for the <see cref="DpsReportCache"/>, which use the real storage client and a local HTTP server
/// </summary>
[TestClass]
[DoNotParallelize]
public class DpsReportCacheTests
{
    #region Constants

    /// <summary>
    /// ID of the report
    /// </summary>
    private const string ReportId = "abcd-20260101-200000_vg";

    /// <summary>
    /// Path of the object which contains the report
    /// </summary>
    private const string ObjectPath = $"/dps.report/{ReportId}.json";

    /// <summary>
    /// JSON of the report
    /// </summary>
    private const string ReportJson = """{"fightName":"Tal-Wächter"}""";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Recorded log entries
    /// </summary>
    private LogRecorder _log;

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Record the log entries
    /// </summary>
    [TestInitialize]
    public void Initialize()
    {
        _log = new LogRecorder();

        LoggingService.Initialize(_log);
    }

    /// <summary>
    /// The service goes back to writing to the console only
    /// </summary>
    [TestCleanup]
    public void Cleanup()
    {
        LoggingService.Initialize();
    }

    /// <summary>
    /// A cached report is returned. The bucket is part of the path and the region part of the signature.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task CachedReportIsReturned()
    {
        using (var server = new StorageServerStub(HttpStatusCode.OK, ReportJson))
        {
            using (var client = CreateClient(server.Endpoint))
            {
                var report = await new DpsReportCache(() => client).Get(ReportId, ReadText).ConfigureAwait(false);

                var request = server.Requests.Single();

                Assert.AreEqual(ReportJson, report);
                Assert.AreEqual("GET", request.Method);
                Assert.AreEqual(ObjectPath, request.Path);
                Assert.Contains("Credential=access/", request.Authorization);
                Assert.Contains("/test-region/s3/", request.Authorization);
                Assert.AreEqual(0, _log.Count);
            }
        }
    }

    /// <summary>
    /// A report which is not cached is no error
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task MissingObjectIsNotLogged()
    {
        using (var server = new StorageServerStub(HttpStatusCode.NotFound, "<Error><Code>NoSuchKey</Code></Error>"))
        {
            using (var client = CreateClient(server.Endpoint))
            {
                Assert.IsNull(await new DpsReportCache(() => client).Get(ReportId, ReadText).ConfigureAwait(false));
                Assert.HasCount(1, server.Requests);
                Assert.AreEqual(0, _log.Count);
            }
        }
    }

    /// <summary>
    /// An error of the storage is logged and treated as a miss, without another attempt
    /// </summary>
    /// <param name="statusCode">Status code of the response</param>
    /// <param name="errorCode">Error code of the response</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    [DataRow(HttpStatusCode.NotFound, "NoSuchBucket")]
    [DataRow(HttpStatusCode.Forbidden, "AccessDenied")]
    [DataRow(HttpStatusCode.ServiceUnavailable, "SlowDown")]
    public async Task StorageErrorIsLoggedOnce(HttpStatusCode statusCode, string errorCode)
    {
        using (var server = new StorageServerStub(statusCode, $"<Error><Code>{errorCode}</Code></Error>"))
        {
            using (var client = CreateClient(server.Endpoint))
            {
                Assert.IsNull(await new DpsReportCache(() => client).Get(ReportId, ReadText).ConfigureAwait(false));
                Assert.HasCount(1, server.Requests);
                AssertError<AmazonS3Exception>();
            }
        }
    }

    /// <summary>
    /// An unreachable storage is logged when reading
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task UnreachableStorageIsLoggedWhenReading()
    {
        using (var client = CreateClient($"127.0.0.1:{StorageServerStub.GetFreePort()}"))
        {
            Assert.IsNull(await new DpsReportCache(() => client).Get(ReportId, ReadText).ConfigureAwait(false));
            AssertError<HttpRequestException>();
        }
    }

    /// <summary>
    /// An unreachable storage is logged when uploading
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task UnreachableStorageIsLoggedWhenUploading()
    {
        using (var client = CreateClient($"127.0.0.1:{StorageServerStub.GetFreePort()}"))
        {
            await new DpsReportCache(() => client).Upload(ReportId, ReportJson).ConfigureAwait(false);

            AssertError<HttpRequestException>();
        }
    }

    /// <summary>
    /// The time limit includes the content, so a storage which stalls after the headers is logged and treated as a miss
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = false)]
    public async Task StallingContentIsLogged()
    {
        // The first request of the process is slow and could exceed the time limit before the content is reached
        using (var server = new StorageServerStub(HttpStatusCode.OK, ReportJson))
        {
            using (var client = CreateClient(server.Endpoint))
            {
                Assert.IsNotNull(await new DpsReportCache(() => client).Get(ReportId, ReadText).ConfigureAwait(false));
            }
        }

        using (var server = new StorageServerStub(HttpStatusCode.OK, ReportJson, true))
        {
            using (var client = CreateClient(server.Endpoint))
            {
                Assert.IsNull(await new DpsReportCache(() => client, TimeSpan.FromSeconds(1)).Get(ReportId, ReadText).ConfigureAwait(false));
                AssertTimeout();
            }
        }
    }

    /// <summary>
    /// An upload to a storage which never answers is logged after the time limit
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = false)]
    public async Task StallingUploadIsLogged()
    {
        using (var listener = new TcpListener(IPAddress.Loopback, 0))
        {
            listener.Start();

            using (var client = CreateClient(listener.LocalEndpoint.ToString()))
            {
                await new DpsReportCache(() => client, TimeSpan.FromSeconds(1)).Upload(ReportId, ReportJson).ConfigureAwait(false);

                AssertTimeout();
            }
        }
    }

    /// <summary>
    /// A cached report which cannot be deserialized is logged and loaded from dps.report
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task InvalidReportIsLoadedFromDpsReport()
    {
        using (var server = new StorageServerStub(HttpStatusCode.OK, "no JSON"))
        {
            using (var client = CreateClient(server.Endpoint))
            {
                using (var messageHandler = new ErrorMessageHandler(ReportJson))
                {
                    var services = new ServiceCollection();

                    services.AddHttpClient(string.Empty).ConfigurePrimaryHttpMessageHandler(() => messageHandler);

                    using (var serviceProvider = services.BuildServiceProvider())
                    {
                        var connector = new DpsReportConnector(serviceProvider.GetRequiredService<IHttpClientFactory>(), new DpsReportCache(() => client));

                        var log = await connector.GetLog(ReportId).ConfigureAwait(false);

                        Assert.AreEqual("Tal-Wächter", log.FightName);
                        Assert.AreEqual(1, messageHandler.RequestCount);
                        AssertError<Newtonsoft.Json.JsonException>();
                    }
                }
            }
        }
    }

    /// <summary>
    /// A report is uploaded unmodified as UTF-8 without a byte order mark
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task ReportIsUploaded()
    {
        using (var server = new StorageServerStub(HttpStatusCode.OK, string.Empty))
        {
            using (var client = CreateClient(server.Endpoint))
            {
                await new DpsReportCache(() => client).Upload(ReportId, ReportJson).ConfigureAwait(false);

                var request = server.Requests.Single();

                Assert.AreEqual("PUT", request.Method);
                Assert.AreEqual(ObjectPath, request.Path);
                Assert.AreEqual("application/json", request.ContentType);
                Assert.IsNull(request.ContentEncoding);
                CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(ReportJson), request.Content);
                Assert.AreEqual(0, _log.Count);
            }
        }
    }

    /// <summary>
    /// Without a client, nothing is cached and nothing is logged
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task NothingIsCachedWithoutClient()
    {
        var services = new ServiceCollection();

        // The tests run in maintenance mode
        services.AddDpsReportCache();

        using (var serviceProvider = services.BuildServiceProvider())
        {
            var cache = serviceProvider.GetRequiredService<DpsReportCache>();

            await cache.Upload(ReportId, ReportJson).ConfigureAwait(false);

            Assert.IsNull(await cache.Get(ReportId, ReadText).ConfigureAwait(false));
            Assert.IsNull(serviceProvider.GetService<IAmazonS3>());
            Assert.AreEqual(0, _log.Count);
        }
    }

    /// <summary>
    /// A missing setting is logged on access and treated as a miss
    /// </summary>
    /// <param name="endpoint">Endpoint</param>
    /// <param name="accessKey">Access key</param>
    /// <param name="secretKey">Secret key</param>
    /// <param name="region">Region</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    [DataRow("", "access", "secret", "test-region")]
    [DataRow("localhost", "", "secret", "test-region")]
    [DataRow("localhost", "access", "", "test-region")]
    [DataRow("localhost", "access", "secret", "")]
    public async Task MissingSettingIsLogged(string endpoint, string accessKey, string secretKey, string region)
    {
        var cache = new DpsReportCache(() => DpsReportCacheRegistration.CreateClient(endpoint, accessKey, secretKey, region));

        Assert.IsNull(await cache.Get(ReportId, ReadText).ConfigureAwait(false));
        AssertError<ArgumentException>();
    }

    /// <summary>
    /// Create a storage client
    /// </summary>
    /// <param name="endpoint">Endpoint</param>
    /// <returns>Client</returns>
    private static IAmazonS3 CreateClient(string endpoint)
    {
        return DpsReportCacheRegistration.CreateClient(endpoint, "access", "secret", "test-region");
    }

    /// <summary>
    /// Read the text of a stream
    /// </summary>
    /// <param name="stream">Stream</param>
    /// <returns>Text</returns>
    private static string ReadText(Stream stream)
    {
        using (var reader = new StreamReader(stream))
        {
            return reader.ReadToEnd();
        }
    }

    /// <summary>
    /// Exactly one error has been logged
    /// </summary>
    /// <typeparam name="T">Type of the logged exception</typeparam>
    private void AssertError<T>()
        where T : Exception
    {
        var entry = _log.Single();

        Assert.AreEqual(LogLevel.Error, entry.Level);
        Assert.IsInstanceOfType<T>(entry.Exception);
    }

    /// <summary>
    /// Exactly one error has been logged, which names the time limit
    /// </summary>
    private void AssertTimeout()
    {
        AssertError<OperationCanceledException>();

        Assert.AreEqual("The time limit of 1 seconds has been exceeded.", _log.Single().Attributes["scruffy.log.additional_information"]);
    }

    #endregion // Methods
}