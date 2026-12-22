using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Scruffy.Services.Core.Telemetry;

/// <summary>
/// Removes secrets from log records before they are exported
/// </summary>
public sealed class SecretRedactingLogProcessor : BaseProcessor<LogRecord>
{
    #region Methods

    /// <summary>
    /// Redacts the attributes of a log record
    /// </summary>
    /// <param name="data">Log record</param>
    private static void RedactAttributes(LogRecord data)
    {
        if (data.Attributes == null)
        {
            return;
        }

        List<KeyValuePair<string, object>> attributes = null;

        for (var index = 0; index < data.Attributes.Count; index++)
        {
            var attribute = data.Attributes[index];

            if (attribute.Value is null or ValueType)
            {
                continue;
            }

            var text = attribute.Value.ToString();
            var redactedText = SecretRedactor.Redact(text);

            if (redactedText != text)
            {
                attributes ??= [.. data.Attributes];
                attributes[index] = new KeyValuePair<string, object>(attribute.Key, redactedText);
            }
        }

        if (attributes != null)
        {
            data.Attributes = attributes;
        }
    }

    /// <summary>
    /// Redacts the exception of a log record. An exception with a secret is replaced by the attributes the exporter would create from it.
    /// </summary>
    /// <param name="data">Log record</param>
    private static void RedactException(LogRecord data)
    {
        if (data.Exception == null)
        {
            return;
        }

        var text = data.Exception.ToString();
        var redactedText = SecretRedactor.Redact(text);

        if (redactedText != text)
        {
            data.Attributes = [
                                  .. data.Attributes ?? [],
                                  new KeyValuePair<string, object>("exception.type", data.Exception.GetType().Name),
                                  new KeyValuePair<string, object>("exception.message", SecretRedactor.Redact(data.Exception.Message)),
                                  new KeyValuePair<string, object>("exception.stacktrace", redactedText)
                              ];
            data.Exception = null;
        }
    }

    #endregion // Methods

    #region BaseProcessor

    /// <inheritdoc/>
    public override void OnEnd(LogRecord data)
    {
        data.FormattedMessage = SecretRedactor.Redact(data.FormattedMessage);
        data.Body = SecretRedactor.Redact(data.Body);

        RedactAttributes(data);
        RedactException(data);
    }

    #endregion // BaseProcessor
}