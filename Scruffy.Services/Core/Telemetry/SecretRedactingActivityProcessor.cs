using System.Diagnostics;

using OpenTelemetry;

namespace Scruffy.Services.Core.Telemetry;

/// <summary>
/// Removes secrets from spans before they are exported. The instrumentation only redacts query strings, but Discord uses tokens in the path.
/// </summary>
public sealed class SecretRedactingActivityProcessor : BaseProcessor<Activity>
{
    #region BaseProcessor

    /// <inheritdoc/>
    public override void OnEnd(Activity data)
    {
        foreach (var (key, value) in data.TagObjects.ToList())
        {
            if (value is null or ValueType)
            {
                continue;
            }

            var text = value.ToString();
            var redactedText = SecretRedactor.Redact(text);

            if (redactedText != text)
            {
                data.SetTag(key, redactedText);
            }
        }

        data.DisplayName = SecretRedactor.Redact(data.DisplayName);

        if (data.StatusDescription != null)
        {
            data.SetStatus(data.Status, SecretRedactor.Redact(data.StatusDescription));
        }
    }

    #endregion // BaseProcessor
}