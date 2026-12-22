using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using OpenTelemetry;
using OpenTelemetry.Logs;

using Scruffy.Services.Core.Telemetry;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for the <see cref="TelemetryService"/> and its processors
/// </summary>
[TestClass]
public class TelemetryServiceTests
{
    #region Constants

    /// <summary>
    /// URL with a token in the path
    /// </summary>
    private const string SecretUrl = "https://discord.com/api/v10/interactions/123/SECRET/callback";

    /// <summary>
    /// URL without the token
    /// </summary>
    private const string RedactedUrl = "https://discord.com/api/v10/interactions/123/Redacted/callback";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Without a valid endpoint or without an instance, nothing is exported and nothing fails
    /// </summary>
    /// <param name="endpoint">Endpoint</param>
    /// <param name="instance">Instance</param>
    [TestMethod]
    [DataRow(null, null)]
    [DataRow("", "")]
    [DataRow("http://localhost:4317", "")]
    [DataRow("", "Instance")]
    [DataRow("no endpoint", "Instance")]
    [DataRow("localhost:4317", "Instance")]
    public void NothingIsExportedWithoutConfiguration(string endpoint, string instance)
    {
        using (var telemetry = CreateTelemetry(endpoint, instance))
        {
            Assert.IsFalse(telemetry.IsExporting);
            Assert.IsEmpty(GetLoggerProviders(telemetry));
        }
    }

    /// <summary>
    /// With an endpoint and an instance, the entries of a host are exported, too
    /// </summary>
    [TestMethod]
    public void HostIsConnectedWithConfiguration()
    {
        using (var telemetry = CreateTelemetry("http://localhost:4317", "Instance"))
        {
            Assert.IsTrue(telemetry.IsExporting);
            Assert.HasCount(1, GetLoggerProviders(telemetry));
        }
    }

    /// <summary>
    /// Secrets are removed from the message and the attributes of a log record
    /// </summary>
    [TestMethod]
    public void LogRecordIsRedacted()
    {
        ProcessLogRecord(logger => logger.LogInformation("Request {Url} {Count}", new Uri(SecretUrl), 1),
                         record =>
                         {
                             Assert.AreEqual($"Request {RedactedUrl} 1", record.FormattedMessage);
                             Assert.AreEqual(RedactedUrl, GetAttribute(record, "Url"));
                             Assert.AreEqual(1, GetAttribute(record, "Count"));
                         });
    }

    /// <summary>
    /// An exception without a secret stays an exception
    /// </summary>
    [TestMethod]
    public void ExceptionIsKept()
    {
        var exception = new InvalidOperationException("Reason");

        ProcessLogRecord(logger => logger.LogError(exception, "Message"),
                         record => Assert.AreSame(exception, record.Exception));
    }

    /// <summary>
    /// An exception with a secret is replaced by the attributes of an exception
    /// </summary>
    [TestMethod]
    public void ExceptionIsRedacted()
    {
        ProcessLogRecord(logger => logger.LogError(new InvalidOperationException(SecretUrl), "Message"),
                         record =>
                         {
                             Assert.IsNull(record.Exception);
                             Assert.AreEqual(nameof(InvalidOperationException), GetAttribute(record, "exception.type"));
                             Assert.AreEqual(RedactedUrl, GetAttribute(record, "exception.message"));
                             Assert.AreEqual($"System.InvalidOperationException: {RedactedUrl}", GetAttribute(record, "exception.stacktrace"));
                         });
    }

    /// <summary>
    /// Secrets are removed from the attributes of a span
    /// </summary>
    [TestMethod]
    public void ActivityIsRedacted()
    {
        using (var activity = new Activity("GET"))
            using (var processor = new SecretRedactingActivityProcessor())
            {
                activity.SetTag("url.full", SecretUrl);
                activity.SetTag("http.response.status_code", 200);

                processor.OnEnd(activity);

                Assert.AreEqual(RedactedUrl, activity.GetTagItem("url.full"));
                Assert.AreEqual(200, activity.GetTagItem("http.response.status_code"));
            }
    }

    /// <summary>
    /// Creates the telemetry
    /// </summary>
    /// <param name="endpoint">Endpoint</param>
    /// <param name="instance">Instance</param>
    /// <returns>Telemetry</returns>
    private static TelemetryService CreateTelemetry(string endpoint, string instance)
    {
        return new TelemetryService(new TelemetrySettings
                                    {
                                        ServiceName = "Scruffy.Test",
                                        Endpoint = endpoint,
                                        Instance = instance
                                    });
    }

    /// <summary>
    /// Returns the logger providers the telemetry adds to a host
    /// </summary>
    /// <param name="telemetry">Telemetry</param>
    /// <returns>Providers</returns>
    private static List<ILoggerProvider> GetLoggerProviders(TelemetryService telemetry)
    {
        using (var serviceProvider = new ServiceCollection().AddLogging(telemetry.AddTo)
                                                            .BuildServiceProvider())
        {
            return serviceProvider.GetServices<ILoggerProvider>().ToList();
        }
    }

    /// <summary>
    /// Writes a log entry and checks the record after the redaction
    /// </summary>
    /// <param name="log">Writes the entry</param>
    /// <param name="check">Checks the record</param>
    private static void ProcessLogRecord(Action<ILogger> log, Action<LogRecord> check)
    {
        // Records are reused after they have been processed, so they are checked in the processor
        using (var checkProcessor = new CallbackLogProcessor(check))
            using (var sdk = OpenTelemetrySdk.Create(builder => builder.WithLogging(logging => logging.AddProcessor(new SecretRedactingLogProcessor())
                                                                                                      .AddProcessor(checkProcessor),
                                                                                    options => options.IncludeFormattedMessage = true)))
            {
                log(sdk.GetLoggerFactory().CreateLogger("Test"));

                Assert.AreEqual(1, checkProcessor.Count);
            }
    }

    /// <summary>
    /// Returns the value of an attribute
    /// </summary>
    /// <param name="record">Log record</param>
    /// <param name="name">Name</param>
    /// <returns>Value</returns>
    private static object GetAttribute(LogRecord record, string name)
    {
        return record.Attributes.Single(attribute => attribute.Key == name).Value;
    }

    #endregion // Methods
}