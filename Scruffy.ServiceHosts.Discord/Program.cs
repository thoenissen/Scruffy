using System.Runtime.InteropServices;
using System.Threading;

using Scruffy.Data.Enumerations.General;
using Scruffy.ServiceHosts.Discord.Discord;
using Scruffy.ServiceHosts.Discord.Endpoints;
using Scruffy.Services.Core;
using Scruffy.Services.Core.Telemetry;

namespace Scruffy.ServiceHosts.Discord;

/// <summary>
/// Main class
/// </summary>
public class Program
{
    #region Fields

    /// <summary>
    /// Wait for program exit
    /// </summary>
    private static readonly TaskCompletionSource<bool> _waitForExitTaskSource = new();

    /// <summary>
    /// Signals that the shutdown has completed
    /// </summary>
    private static readonly ManualResetEventSlim _shutdownComplete = new(false);

    /// <summary>
    /// Telemetry
    /// </summary>
    private static TelemetryService _telemetry;

    /// <summary>
    /// Registration of the termination signal, which has to stay referenced until the process exits
    /// </summary>
    private static PosixSignalRegistration _terminationRegistration;

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Main entry point
    /// </summary>
    /// <returns>Task</returns>
    public static async Task Main()
    {
        Console.CancelKeyPress += OnCancelKeyPress;
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;

        // The runtime does not raise ProcessExit for SIGTERM, which stops a container
        _terminationRegistration = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnTerminationSignal);

        try
        {
            _telemetry = TelemetryService.Start("Scruffy.ServiceHosts.Discord");

            LoggingService.AddServiceLogEntry(LogEntryLevel.Information, nameof(Program), "Start", null);

            var discordBot = new DiscordBot();

            await using (discordBot.ConfigureAwait(false))
            {
                await discordBot.StartAsync()
                                .ConfigureAwait(false);

                var webApp = RestApiHost.Create(_telemetry);

                await using (webApp.ConfigureAwait(false))
                {
                    await webApp.StartAsync()
                                .ConfigureAwait(false);

                    await _waitForExitTaskSource.Task.ConfigureAwait(false);

                    await webApp.StopAsync()
                                .ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex)
        {
            LoggingService.AddServiceLogEntry(LogEntryLevel.CriticalError, nameof(Program), null, null, ex);
        }
        finally
        {
            LoggingService.AddServiceLogEntry(LogEntryLevel.Information, nameof(Program), "End", null);

            _shutdownComplete.Set();
        }
    }

    /// <summary>
    /// The cancel key was pressed
    /// </summary>
    /// <param name="sender">Sender</param>
    /// <param name="eventArgs">Arguments</param>
    private static void OnCancelKeyPress(object sender, ConsoleCancelEventArgs eventArgs)
    {
        LoggingService.AddServiceLogEntry(LogEntryLevel.Information, nameof(Program), "OnCancelKeyPress", null);

        eventArgs.Cancel = true;

        _waitForExitTaskSource.TrySetResult(true);
    }

    /// <summary>
    /// The process was asked to terminate
    /// </summary>
    /// <param name="context">Context</param>
    private static void OnTerminationSignal(PosixSignalContext context)
    {
        LoggingService.AddServiceLogEntry(LogEntryLevel.Information, nameof(Program), "OnTerminationSignal", null);

        context.Cancel = true;

        _waitForExitTaskSource.TrySetResult(true);
    }

    /// <summary>
    /// Occurs when the default application domain's parent process exits
    /// </summary>
    /// <param name="sender">Sender</param>
    /// <param name="eventArgs">Argument</param>
    private static void OnProcessExit(object sender, EventArgs eventArgs)
    {
        LoggingService.AddServiceLogEntry(LogEntryLevel.Information, nameof(Program), "OnProcessExit", null);

        _waitForExitTaskSource.TrySetResult(true);

        _shutdownComplete.Wait(TimeSpan.FromSeconds(30));

        // This is the last step of every exit, so the telemetry also contains the entries of the shutdown
        _telemetry?.Dispose();
    }

    #endregion // Methods
}