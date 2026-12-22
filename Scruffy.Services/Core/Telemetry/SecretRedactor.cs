using System.Text.RegularExpressions;

namespace Scruffy.Services.Core.Telemetry;

/// <summary>
/// Removes secrets from texts which leave the application as logs or traces
/// </summary>
public static partial class SecretRedactor
{
    #region Fields

    /// <summary>
    /// Text which replaces a secret
    /// </summary>
    public const string Replacement = "Redacted";

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Replaces all known secrets
    /// </summary>
    /// <param name="text">Text</param>
    /// <returns>Text without secrets</returns>
    public static string Redact(string text)
    {
        return string.IsNullOrEmpty(text)
                   ? text
                   : SecretRegex().Replace(text, Replacement);
    }

    /// <summary>
    /// Matches the secrets:
    /// Guild Wars 2 API keys,
    /// Discord interaction tokens,
    /// Discord tokens after the ID of an interaction or webhook,
    /// keys and tokens in query strings,
    /// bearer tokens
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex("""
                    \b[0-9A-F]{8}(?:-[0-9A-F]{4}){3}-[0-9A-F]{20}(?:-[0-9A-F]{4}){3}-[0-9A-F]{12}\b
                    | \baW50ZXJhY3Rpb246[\w\-]+
                    | (?<=\b(?:interactions|webhooks)/[0-9]+/)[^/\s?"']+
                    | (?<=\b[0-9]{17,20}/)[\w\-]{60,}
                    | (?<=\b(?:userToken|access_token|refresh_token|client_secret|api_?key|token|X-Amz-Credential|X-Amz-Signature)=)[^&\s"']+
                    | (?<=[?&]code=)[^&\s"']+
                    | (?<=\bBearer\s)[^\s"']+
                    """,
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex SecretRegex();

    #endregion // Methods
}