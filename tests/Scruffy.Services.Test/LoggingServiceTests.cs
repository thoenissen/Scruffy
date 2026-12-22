using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Data.Enumerations.General;
using Scruffy.Services.Core;
using Scruffy.Services.WebApi;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for the <see cref="LoggingService"/>
/// </summary>
[TestClass]
[DoNotParallelize]
public class LoggingServiceTests
{
    #region Methods

    /// <summary>
    /// The service goes back to writing to the console only
    /// </summary>
    [TestCleanup]
    public void Cleanup()
    {
        LoggingService.Initialize();
    }

    /// <summary>
    /// Every level is mapped to the level of the logger
    /// </summary>
    /// <param name="level">Level</param>
    /// <param name="expected">Expected level</param>
    [TestMethod]
    [DataRow(LogEntryLevel.Verbose, LogLevel.Trace)]
    [DataRow(LogEntryLevel.Debug, LogLevel.Debug)]
    [DataRow(LogEntryLevel.Information, LogLevel.Information)]
    [DataRow(LogEntryLevel.Warning, LogLevel.Warning)]
    [DataRow(LogEntryLevel.Error, LogLevel.Error)]
    [DataRow(LogEntryLevel.CriticalError, LogLevel.Critical)]
    public void LevelIsMapped(LogEntryLevel level, LogLevel expected)
    {
        var recorder = Record(() => LoggingService.AddServiceLogEntry(level, "Source", "Message", null));

        Assert.AreEqual(expected, recorder.Single().Level);
    }

    /// <summary>
    /// All details of an entry are structured attributes
    /// </summary>
    [TestMethod]
    public void DetailsAreAttributes()
    {
        var entry = Record(() => LoggingService.AddJobLogEntry(LogEntryLevel.Information, "Source", "Action", "Message", "Details")).Single();

        Assert.AreEqual("Message", entry.Message);
        CollectionAssert.AreEquivalent(new Dictionary<string, object>
                                       {
                                           ["scruffy.log.type"] = "Job",
                                           ["scruffy.log.source"] = "Source",
                                           ["scruffy.log.sub_source"] = "Action",
                                           ["scruffy.log.additional_information"] = "Details"
                                       },
                                       entry.Attributes);
    }

    /// <summary>
    /// Details without a value are omitted
    /// </summary>
    [TestMethod]
    public void EmptyDetailsAreOmitted()
    {
        var entry = Record(() => LoggingService.AddServiceLogEntry(LogEntryLevel.Information, null, null, null)).Single();

        Assert.AreEqual(string.Empty, entry.Message);
        CollectionAssert.AreEquivalent(new Dictionary<string, object>
                                       {
                                           ["scruffy.log.type"] = "Service"
                                       },
                                       entry.Attributes);
    }

    /// <summary>
    /// Custom data is serialized with its nested objects
    /// </summary>
    [TestMethod]
    public void CustomDataIsSerialized()
    {
        var entry = Record(() => LoggingService.AddServiceLogEntry(LogEntryLevel.Warning,
                                                                   "Source",
                                                                   "Message",
                                                                   null,
                                                                   new
                                                                   {
                                                                       HttpStatusCode.NotFound,
                                                                       Nested = new
                                                                                {
                                                                                    Value = 1
                                                                                }
                                                                   })).Single();

        Assert.AreEqual("""{"NotFound":"NotFound","Nested":{"Value":1}}""", entry.Attributes["scruffy.log.custom_data"]);
    }

    /// <summary>
    /// An exception is passed as exception, even if its static type selects the overload for custom data
    /// </summary>
    [TestMethod]
    public void ExceptionIsPassedAsException()
    {
        var exception = new InvalidOperationException("Reason");

        var entry = Record(() => LoggingService.AddServiceLogEntry(LogEntryLevel.Error, "Source", null, null, exception)).Single();

        Assert.AreSame(exception, entry.Exception);
        Assert.AreEqual("Reason", entry.Message);
        Assert.DoesNotContain("scruffy.log.custom_data", entry.Attributes.Keys);
    }

    /// <summary>
    /// The error code which is shown to the user is an attribute of the entry
    /// </summary>
    [TestMethod]
    public void ErrorCodeIsAttribute()
    {
        var errorCode = 0;

        var entry = Record(() => errorCode = LoggingService.AddInteractionErrorLogEntry("Id", "Message", "User", new InvalidOperationException())).Single();

        Assert.AreEqual(LogLevel.Critical, entry.Level);
        Assert.AreEqual(string.Format(CultureInfo.InvariantCulture, "0x{0:X}", errorCode), entry.Attributes["scruffy.error_code"]);
        Assert.MatchesRegex("^0x[0-9A-F]{6}$", (string)entry.Attributes["scruffy.error_code"]);
    }

    /// <summary>
    /// Without a logger, entries can be written and the user still gets an error code
    /// </summary>
    [TestMethod]
    public void LoggerIsOptional()
    {
        LoggingService.Initialize();

        Assert.IsGreaterThan(0, LoggingService.AddInteractionErrorLogEntry("Id", "Message", "User", new InvalidOperationException()));
    }

    /// <summary>
    /// A failing logger does not interrupt the caller
    /// </summary>
    [TestMethod]
    public void FailingLoggerIsIgnored()
    {
        LoggingService.Initialize(new LogRecorder
                                  {
                                      Failure = new InvalidOperationException()
                                  });

        LoggingService.AddServiceLogEntry(LogEntryLevel.Information, "Source", "Message", null);
    }

    /// <summary>
    /// A failed request to the Guild Wars 2 API is logged without the API key
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task FailedRequestIsLoggedWithoutApiKey()
    {
        var recorder = new LogRecorder();

        LoggingService.Initialize(recorder);

        using (var handler = new ErrorMessageHandler("""{"text":"unknown"}"""))
            using (var client = new HttpClient(handler, false))
            {
                var connector = new GuildWars2ApiConnector(client, "SECRET-KEY");

                await using (connector.ConfigureAwait(false))
                {
                    await Assert.ThrowsExactlyAsync<HttpRequestException>(connector.GetTokenInformationAsync).ConfigureAwait(false);
                }
            }

        var customData = (string)recorder.Single().Attributes["scruffy.log.custom_data"];

        Assert.Contains("https://api.guildwars2.com/v2/tokeninfo", customData);
        Assert.DoesNotContain("SECRET-KEY", customData);
    }

    /// <summary>
    /// The exception for an API key which is no valid header does not contain the key
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task InvalidHeaderIsReportedWithoutApiKey()
    {
        using (var handler = new ErrorMessageHandler("{}"))
            using (var client = new HttpClient(handler, false))
            {
                var connector = new GuildWars2ApiConnector(client, "SECRET-KEY\n");

                await using (connector.ConfigureAwait(false))
                {
                    var exception = await Assert.ThrowsExactlyAsync<FormatException>(connector.GetTokenInformationAsync).ConfigureAwait(false);

                    Assert.DoesNotContain("SECRET-KEY", exception.ToString());
                }
            }
    }

    /// <summary>
    /// Records the entries of an action
    /// </summary>
    /// <param name="action">Action</param>
    /// <returns>Recorder</returns>
    private static LogRecorder Record(Action action)
    {
        var recorder = new LogRecorder();

        LoggingService.Initialize(recorder);

        action();

        return recorder;
    }

    #endregion // Methods
}