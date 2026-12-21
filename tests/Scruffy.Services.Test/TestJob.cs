using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

using Scruffy.Services.Core.JobScheduler;

namespace Scruffy.Services.Test;

/// <summary>
/// Job whose behavior is defined by a test
/// </summary>
internal sealed class TestJob : IAsyncJob, IDisposable
{
    #region Fields

    /// <summary>
    /// Started runs which no test has waited for yet
    /// </summary>
    private readonly Channel<int> _startedRuns = Channel.CreateUnbounded<int>();

    /// <summary>
    /// Number of started runs
    /// </summary>
    private int _runs;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Called by each run
    /// </summary>
    public Func<Task> OnExecute { get; init; } = () => Task.CompletedTask;

    /// <summary>
    /// Called when the job is disposed
    /// </summary>
    public Action OnDispose { get; init; } = () =>
                                             {
                                             };

    /// <summary>
    /// Number of started runs
    /// </summary>
    public int Runs => Volatile.Read(ref _runs);

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Waits until one more run has started
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task WaitForRunAsync()
    {
        return _startedRuns.Reader
                           .ReadAsync()
                           .AsTask()
                           .WaitAsync(TimeSpan.FromSeconds(30));
    }

    #endregion // Methods

    #region IAsyncJob

    /// <inheritdoc/>
    public Task ExecuteAsync()
    {
        _startedRuns.Writer.TryWrite(Interlocked.Increment(ref _runs));

        return OnExecute();
    }

    #endregion // IAsyncJob

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        OnDispose();
    }

    #endregion // IDisposable
}