using Microsoft.Extensions.DependencyInjection;

using Scruffy.Data.Enumerations.General;
using Scruffy.Services.Core.Localization;

namespace Scruffy.Services.Core.JobScheduler;

/// <summary>
/// Asynchronous executing of a job
/// </summary>
public abstract class LocatedAsyncJob : IAsyncJob
{
    #region Methods

    /// <summary>
    /// Executes the job
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public abstract Task ExecuteOverrideAsync();

    #endregion // Methods

    #region Properties

    /// <summary>
    /// Localized group
    /// </summary>
    public LocalizationGroup LocalizationGroup => field ??= ServiceProviderContainer.Current
                                                                                    .GetServiceProvider()
                                                                                    .GetRequiredService<LocalizationService>()
                                                                                    .GetGroup(GetType().Name);

    #endregion // Properties

    #region IAsyncJob

    /// <inheritdoc/>
    public async Task ExecuteAsync()
    {
        try
        {
            LoggingService.AddJobLogEntry(LogEntryLevel.Information, GetType().Name, "Job started");

            await ExecuteOverrideAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LoggingService.AddJobLogEntry(LogEntryLevel.CriticalError, GetType().Name, ex.Message, null, ex);
        }
    }

    #endregion // IAsyncJob
}