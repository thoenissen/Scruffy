namespace Scruffy.Services.Core.JobScheduler;

/// <summary>
/// Asynchronous job
/// </summary>
public interface IAsyncJob
{
    #region Methods

    /// <summary>
    /// Executes the job
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task ExecuteAsync();

    #endregion // Methods
}