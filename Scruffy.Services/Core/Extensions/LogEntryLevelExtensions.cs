using Microsoft.Extensions.Logging;

using Scruffy.Data.Enumerations.General;

namespace Scruffy.Services.Core.Extensions;

/// <summary>
/// <see cref="LogEntryLevel"/> extensions
/// </summary>
public static class LogEntryLevelExtensions
{
    #region Methods

    /// <summary>
    /// Returns the matching <see cref="LogLevel"/>
    /// </summary>
    /// <param name="level">Level</param>
    /// <returns>The matching level</returns>
    public static LogLevel ToLogLevel(this LogEntryLevel level)
    {
        return level switch
               {
                   LogEntryLevel.Verbose => LogLevel.Trace,
                   LogEntryLevel.Debug => LogLevel.Debug,
                   LogEntryLevel.Information => LogLevel.Information,
                   LogEntryLevel.Warning => LogLevel.Warning,
                   LogEntryLevel.Error => LogLevel.Error,
                   LogEntryLevel.CriticalError => LogLevel.Critical,
                   _ => LogLevel.Warning
               };
    }

    #endregion // Methods
}