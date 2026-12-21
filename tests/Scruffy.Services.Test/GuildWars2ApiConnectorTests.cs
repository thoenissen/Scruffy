using System.Net.Http;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.Core.Exceptions.WebApi;
using Scruffy.Services.WebApi;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for the error handling of <see cref="GuildWars2ApiConnector"/>
/// </summary>
[TestClass]
public class GuildWars2ApiConnectorTests
{
    #region Methods

    /// <summary>
    /// Error texts of an invalid API key result in a permission exception without a retry
    /// </summary>
    /// <param name="text">Error text</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    [DataRow("invalid key")]
    [DataRow("Invalid access token")]
    [DataRow("account does not have game access")]
    public async Task InvalidKeyThrowsPermissionException(string text)
    {
        using (var handler = new ErrorMessageHandler($$"""{"text":"{{text}}"}"""))
        {
            await Assert.ThrowsExactlyAsync<MissingGuildWars2ApiPermissionException>(() => RequestAsync(handler)).ConfigureAwait(false);

            Assert.AreEqual(1, handler.RequestCount);
        }
    }

    /// <summary>
    /// A timeout of the API is retried
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task TimeoutIsRetried()
    {
        using (var handler = new ErrorMessageHandler("""{"text":"ErrTimeout"}"""))
        {
            await Assert.ThrowsExactlyAsync<HttpRequestException>(() => RequestAsync(handler)).ConfigureAwait(false);

            Assert.AreEqual(3, handler.RequestCount);
        }
    }

    /// <summary>
    /// All other errors, even with unexpected content, are not retried
    /// </summary>
    /// <param name="content">Content of the response</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    [DataRow("""{"text":"unknown"}""")]
    [DataRow("""{"text":1}""")]
    [DataRow("{}")]
    [DataRow("[]")]
    [DataRow("no json")]
    public async Task OtherErrorsAreNotRetried(string content)
    {
        using (var handler = new ErrorMessageHandler(content))
        {
            await Assert.ThrowsExactlyAsync<HttpRequestException>(() => RequestAsync(handler)).ConfigureAwait(false);

            Assert.AreEqual(1, handler.RequestCount);
        }
    }

    /// <summary>
    /// Sends a request
    /// </summary>
    /// <param name="handler">Handler</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task RequestAsync(ErrorMessageHandler handler)
    {
        using (var client = new HttpClient(handler, false))
        {
            var connector = new GuildWars2ApiConnector(client, null);

            await using (connector.ConfigureAwait(false))
            {
                await connector.GetTokenInformationAsync().ConfigureAwait(false);
            }
        }
    }

    #endregion // Methods
}