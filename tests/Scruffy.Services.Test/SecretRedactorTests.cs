using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.Core.Telemetry;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for the <see cref="SecretRedactor"/>
/// </summary>
[TestClass]
public class SecretRedactorTests
{
    #region Methods

    /// <summary>
    /// Secrets are replaced and the text around them stays
    /// </summary>
    /// <param name="text">Text</param>
    /// <param name="expected">Expected text</param>
    [TestMethod]
    [DataRow("https://discord.com/api/v10/interactions/123/aToken_1-2/callback", "https://discord.com/api/v10/interactions/123/Redacted/callback")]
    [DataRow("https://discord.com/api/v10/webhooks/123/aToken_1-2/messages/@original", "https://discord.com/api/v10/webhooks/123/Redacted/messages/@original")]
    [DataRow("https://discord.com/api/v10/webhooks/123/aToken?wait=true", "https://discord.com/api/v10/webhooks/123/Redacted?wait=true")]
    [DataRow("Rate limit triggered: hash:123/aW50ZXJhY3Rpb246MTIz", "Rate limit triggered: hash:123/Redacted")]
    [DataRow("Rate limit triggered: hash:123456789012345678/0123456789_0123456789-0123456789_0123456789-0123456789_0123456789-ab", "Rate limit triggered: hash:123456789012345678/Redacted")]
    [DataRow("https://dps.report/getUploads?userToken=abc123&page=1", "https://dps.report/getUploads?userToken=Redacted&page=1")]
    [DataRow("https://api.guildwars2.com/v2/account?access_token=abc", "https://api.guildwars2.com/v2/account?access_token=Redacted")]
    [DataRow("https://localhost/signin-discord?code=abc&state=1", "https://localhost/signin-discord?code=Redacted&state=1")]
    [DataRow("/signin-discord?state=1&code=abc", "/signin-discord?state=1&code=Redacted")]
    [DataRow("The value 'Bearer abc' is invalid.", "The value 'Bearer Redacted' is invalid.")]
    [DataRow("Key 01234567-89ab-CDEF-0123-0123456789ABCDEF0123-4567-89AB-CDEF-0123456789AB!", "Key Redacted!")]
    public void SecretIsReplaced(string text, string expected)
    {
        Assert.AreEqual(expected, SecretRedactor.Redact(text));
    }

    /// <summary>
    /// Texts without secrets stay as they are
    /// </summary>
    /// <param name="text">Text</param>
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("https://discord.com/api/v10/channels/123456789012345678/messages/123456789012345678")]
    [DataRow("https://api.guildwars2.com/v2/guild/116E0C0E-0035-44A9-BB22-4AE3E23127E5/log?since=1")]
    [DataRow("The request failed (error code=5, code=6)")]
    [DataRow("Role granted: configuration 1; user: 123456789012345678; role: 123456789012345678")]
    public void OtherTextIsKept(string text)
    {
        Assert.AreEqual(text, SecretRedactor.Redact(text));
    }

    #endregion // Methods
}