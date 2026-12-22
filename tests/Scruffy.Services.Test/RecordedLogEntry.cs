using System;
using System.Collections.Generic;

using Microsoft.Extensions.Logging;

namespace Scruffy.Services.Test;

/// <summary>
/// Entry of the <see cref="LogRecorder"/>
/// </summary>
/// <param name="Level">Level</param>
/// <param name="Message">Message</param>
/// <param name="Exception">Exception</param>
/// <param name="Attributes">Attributes</param>
internal sealed record RecordedLogEntry(LogLevel Level, string Message, Exception Exception, Dictionary<string, object> Attributes);