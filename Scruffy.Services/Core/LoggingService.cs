using System.Security.Cryptography;

using Discord;
using Discord.Interactions;

using Microsoft.Extensions.Logging;

using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

using Scruffy.Data.Enumerations.General;
using Scruffy.Services.Core.Extensions;
using Scruffy.Services.Core.Telemetry;
using Scruffy.Services.Discord.Extensions;

namespace Scruffy.Services.Core;

/// <summary>
/// Logging service
/// </summary>
public class LoggingService
{
    #region Fields

    /// <summary>
    /// Attribute: <see cref="LogEntryType"/>
    /// </summary>
    public const string TypeAttribute = "scruffy.log.type";

    /// <summary>
    /// Attribute: Source
    /// </summary>
    public const string SourceAttribute = "scruffy.log.source";

    /// <summary>
    /// Attribute: Additional source specification
    /// </summary>
    public const string SubSourceAttribute = "scruffy.log.sub_source";

    /// <summary>
    /// Attribute: Additional information
    /// </summary>
    public const string AdditionalInformationAttribute = "scruffy.log.additional_information";

    /// <summary>
    /// Attribute: Custom data as JSON
    /// </summary>
    public const string CustomDataAttribute = "scruffy.log.custom_data";

    /// <summary>
    /// Attribute: Error code which is shown to the user
    /// </summary>
    public const string ErrorCodeAttribute = "scruffy.error_code";

    /// <summary>
    /// Serializer settings of the custom data
    /// </summary>
    private static readonly JsonSerializerSettings _customDataSerializerSettings = new()
                                                                                   {
                                                                                       ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                                                                                       Converters = [new StringEnumConverter()]
                                                                                   };

    /// <summary>
    /// Current instance
    /// </summary>
    private static LoggingService _current;

    /// <summary>
    /// Logger or <c>null</c> if the entries are only written to the console
    /// </summary>
    private readonly ILogger _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="logger">Logger</param>
    private LoggingService(ILogger logger)
    {
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Initialize
    /// </summary>
    /// <param name="logger">Logger which receives all entries. It must not write to the console, because this service already does. Without a logger, the entries are only written to the console.</param>
    public static void Initialize(ILogger logger = null)
    {
        _current = new LoggingService(logger);
    }

    /// <summary>
    /// Adding a log entry
    /// </summary>
    /// <param name="level">Level</param>
    /// <param name="qualifiedCommandName">Command name</param>
    /// <param name="lastUserCommand">Last user commands</param>
    /// <param name="message">Message</param>
    /// <param name="additionalInformation">Additional information</param>
    /// <param name="ex">Exception</param>
    public static void AddTextCommandLogEntry(LogEntryLevel level, string qualifiedCommandName, string lastUserCommand, string message, string additionalInformation = null, Exception ex = null)
    {
        _current?.WriteLine<object>(LogEntryType.Command, level, qualifiedCommandName, lastUserCommand, message, additionalInformation, ex, null);
    }

    /// <summary>
    /// Adding a log entry
    /// </summary>
    /// <param name="level">Level</param>
    /// <param name="customId">Custom id</param>
    /// <param name="message">Message</param>
    /// <param name="additionalInformation">Additional information</param>
    /// <param name="ex">Exception</param>
    public static void AddInteractionLogEntry(LogEntryLevel level, string customId, string message, string additionalInformation, Exception ex = null)
    {
        _current?.WriteLine<object>(LogEntryType.ComponentInteraction, level, customId, null, message, additionalInformation, ex, null);
    }

    /// <summary>
    /// Adding a log entry for an unhandled exception which is reported to the user with an error code
    /// </summary>
    /// <param name="customId">Custom id</param>
    /// <param name="message">Message</param>
    /// <param name="additionalInformation">Additional information</param>
    /// <param name="ex">Exception</param>
    /// <returns>Random error code, which is also an attribute of the log entry (<c>0x</c> followed by six hexadecimal digits)</returns>
    public static int AddInteractionErrorLogEntry(string customId, string message, string additionalInformation, Exception ex)
    {
        var errorCode = RandomNumberGenerator.GetInt32(0x100000, 0x1000000);

        _current?.WriteLine<object>(LogEntryType.ComponentInteraction, LogEntryLevel.CriticalError, customId, null, message, additionalInformation, ex, null, errorCode);

        return errorCode;
    }

    /// <summary>
    /// Adding a log entry
    /// </summary>
    /// <param name="level">Level</param>
    /// <param name="group">Command group</param>
    /// <param name="command">Command name</param>
    /// <param name="message">Message</param>
    /// <param name="additionalInformation">Additional information</param>
    /// <param name="ex">Exception</param>
    public static void AddMessageComponentCommandLogEntry(LogEntryLevel level, string group, string command, string message, string additionalInformation = null, Exception ex = null)
    {
        _current?.WriteLine<object>(LogEntryType.Command, level, group, command, message, additionalInformation, ex, null);
    }

    /// <summary>
    /// Adding a log entry
    /// </summary>
    /// <param name="level">Level</param>
    /// <param name="className">Class name</param>
    /// <param name="message">Message</param>
    /// <param name="additionalInformation">Additional information</param>
    /// <param name="ex">Exception</param>
    public static void AddJobLogEntry(LogEntryLevel level, string className, string message, string additionalInformation = null, Exception ex = null)
    {
        _current?.WriteLine<object>(LogEntryType.Job, level, className, null, message, additionalInformation, ex, null);
    }

    /// <summary>
    /// Adding a log entry
    /// </summary>
    /// <param name="level">Level</param>
    /// <param name="className">Class name</param>
    /// <param name="action">Action</param>
    /// <param name="message">Message</param>
    /// <param name="additionalInformation">Additional information</param>
    /// <param name="ex">Exception</param>
    public static void AddJobLogEntry(LogEntryLevel level, string className, string action, string message, string additionalInformation = null, Exception ex = null)
    {
        _current?.WriteLine<object>(LogEntryType.Job, level, className, action, message, additionalInformation, ex, null);
    }

    /// <summary>
    /// Adding a log entry
    /// </summary>
    /// <param name="level">Level</param>
    /// <param name="className">Class name</param>
    /// <param name="message">Message</param>
    /// <param name="additionalInformation">Additional information</param>
    /// <param name="ex">Exception</param>
    public static void AddServiceLogEntry(LogEntryLevel level, string className, string message, string additionalInformation, Exception ex = null)
    {
        _current?.WriteLine<object>(LogEntryType.Service, level, className, null, message, additionalInformation, ex, null);
    }

    /// <summary>
    /// Adding a log entry
    /// </summary>
    /// <typeparam name="T">Custom data type</typeparam>
    /// <param name="level">Level</param>
    /// <param name="className">Class name</param>
    /// <param name="message">Message</param>
    /// <param name="additionalInformation">Additional information</param>
    /// <param name="customData">Custom data</param>
    public static void AddServiceLogEntry<T>(LogEntryLevel level, string className, string message, string additionalInformation, T customData)
    {
        _current?.WriteLine(LogEntryType.Service, level, className, null, message, additionalInformation, customData as Exception, customData is Exception ? default : customData);
    }

    /// <summary>
    /// Adding a log entry
    /// </summary>
    /// <param name="level">Level</param>
    /// <param name="className">Class name</param>
    /// <param name="action">Action</param>
    /// <param name="message">Message</param>
    /// <param name="additionalInformation">Additional information</param>
    /// <param name="ex">Exception</param>
    public static void AddServiceLogEntry(LogEntryLevel level, string className, string action, string message, string additionalInformation, Exception ex = null)
    {
        _current?.WriteLine<object>(LogEntryType.Service, level, className, action, message, additionalInformation, ex, null);
    }

    /// <summary>
    /// Writing <see cref="InteractionService"/> log messages
    /// </summary>
    /// <param name="logMessage">Log message</param>
    public static void AddInteractionServiceLog(LogMessage logMessage)
    {
        _current?.WriteLine<object>(LogEntryType.InteractionService, logMessage.Severity.ToLogEntryLevel(), logMessage.Source, null, logMessage.Message, null, logMessage.Exception, null);
    }

    /// <summary>
    /// Writing <see cref="IDiscordClient"/> log messages
    /// </summary>
    /// <param name="logMessage">Log message</param>
    public static void AddDiscordClientLog(LogMessage logMessage)
    {
        _current?.WriteLine<object>(LogEntryType.DiscordClient, logMessage.Severity.ToLogEntryLevel(), logMessage.Source, null, logMessage.Message, null, logMessage.Exception, null);
    }

    /// <summary>
    /// Adds an attribute if it has a value
    /// </summary>
    /// <param name="attributes">Attributes</param>
    /// <param name="name">Name</param>
    /// <param name="value">Value</param>
    private static void AddAttribute(List<KeyValuePair<string, object>> attributes, string name, string value)
    {
        if (string.IsNullOrWhiteSpace(value) == false)
        {
            attributes.Add(new KeyValuePair<string, object>(name, value));
        }
    }

    /// <summary>
    /// Serializes the custom data
    /// </summary>
    /// <typeparam name="T">Custom data type</typeparam>
    /// <param name="customData">Custom data</param>
    /// <returns>JSON or <c>null</c> without custom data</returns>
    private static string SerializeCustomData<T>(T customData)
    {
        if (customData == null)
        {
            return null;
        }

        try
        {
            return JsonConvert.SerializeObject(customData, _customDataSerializerSettings);
        }
        catch (JsonException ex)
        {
            return $"The custom data could not be serialized: {ex.Message}";
        }
    }

    /// <summary>
    /// Write line to log
    /// </summary>
    /// <typeparam name="T">Custom data type</typeparam>
    /// <param name="type">Type</param>
    /// <param name="level">Level</param>
    /// <param name="source">Source</param>
    /// <param name="subSource">Sub source</param>
    /// <param name="message">Message</param>
    /// <param name="additionalInformation">Additional Information</param>
    /// <param name="ex">Exception</param>
    /// <param name="customData">Custom data</param>
    /// <param name="errorCode">Error code</param>
    private void WriteLine<T>(LogEntryType type, LogEntryLevel level, string source, string subSource, string message, string additionalInformation, Exception ex, T customData, int? errorCode = null)
    {
        Console.WriteLine(SecretRedactor.Redact($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level}] [{source}{(string.IsNullOrWhiteSpace(subSource) ? string.Empty : "|")}{(string.IsNullOrWhiteSpace(subSource) ? string.Empty : subSource)}]: {message}{(string.IsNullOrWhiteSpace(additionalInformation) ? null : " - ")}{additionalInformation}{(ex != null ? $" - {ex}" : string.Empty)}"));

        if (_logger == null)
        {
            return;
        }

        try
        {
            var attributes = new List<KeyValuePair<string, object>>
                             {
                                 new(TypeAttribute, type.ToString())
                             };

            AddAttribute(attributes, SourceAttribute, source);
            AddAttribute(attributes, SubSourceAttribute, subSource);
            AddAttribute(attributes, AdditionalInformationAttribute, additionalInformation);
            AddAttribute(attributes, CustomDataAttribute, SerializeCustomData(customData));

            if (errorCode != null)
            {
                attributes.Add(new KeyValuePair<string, object>(ErrorCodeAttribute, $"0x{errorCode:X}"));
            }

            _logger.Log(level.ToLogLevel(),
                        default,
                        attributes,
                        ex,
                        (_, exception) => message ?? exception?.Message ?? string.Empty);
        }
        catch (Exception loggerException)
        {
            // A log entry must never interrupt the caller
            Console.WriteLine(SecretRedactor.Redact($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss} {LogEntryLevel.Error}] [{nameof(LoggingService)}]: The log entry could not be exported. - {loggerException}"));
        }
    }

    #endregion // Methods
}