using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.Core.JobScheduler;
using Scruffy.Services.Core.Localization;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="JobScheduler"/>
/// </summary>
[TestClass]
public class JobSchedulerTests
{
    #region Fields

    /// <summary>
    /// Thursday, 12:00 in Germany
    /// </summary>
    private static readonly DateTimeOffset _start = new(2026, 1, 15, 12, 0, 0, TimeSpan.FromHours(1));

    /// <summary>
    /// German time zone
    /// </summary>
    private static readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    #endregion // Fields

    #region Methods

    /// <summary>
    /// A job in the past starts immediately, and adding it does not wait for the job
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task AddJobInThePastRunsImmediatelyWithoutBlocking()
    {
        var release = new TaskCompletionSource();
        var wasReleased = false;
        var clock = new ManualTimeProvider(_start, _timeZone);
        var scheduler = new JobScheduler(clock);
        var job = new TestJob
                  {
                      OnExecute = () =>
                                  {
                                      // Never released in time if the job runs on the thread of the caller
                                      wasReleased = release.Task.Wait(TimeSpan.FromSeconds(30));

                                      return Task.CompletedTask;
                                  }
                  };

        scheduler.AddJob(job, _start.DateTime.AddSeconds(-1));
        release.SetResult();

        await job.WaitForRunAsync().ConfigureAwait(false);
        await StopAsync(scheduler).ConfigureAwait(false);

        Assert.IsTrue(wasReleased);
        Assert.AreEqual(1, job.Runs);
    }

    /// <summary>
    /// A date beyond the maximum duration of a timer is reached with several timers
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task AddJobInTheFarFutureRunsWhenDue()
    {
        var clock = new ManualTimeProvider(_start, _timeZone);
        var scheduler = new JobScheduler(clock);
        var job = new TestJob();
        var dueTime = _start.AddYears(2);

        scheduler.AddJob(job, dueTime.DateTime);

        await clock.WaitForTimerAsync().ConfigureAwait(false);
        clock.MoveTo(dueTime.AddMilliseconds(-1));

        // A new timer proves that the job has not been started
        await clock.WaitForTimerAsync().ConfigureAwait(false);
        Assert.AreEqual(0, job.Runs);

        clock.MoveTo(dueTime);
        await job.WaitForRunAsync().ConfigureAwait(false);
        await StopAsync(scheduler).ConfigureAwait(false);

        Assert.AreEqual(1, job.Runs);
    }

    /// <summary>
    /// A timer which fires early neither starts the job early nor twice
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task EarlyTimerDoesNotStartJob()
    {
        var clock = new ManualTimeProvider(_start, _timeZone);
        var scheduler = new JobScheduler(clock);
        var job = new TestJob();

        scheduler.AddWeeklyJob(job, DayOfWeek.Thursday, new TimeSpan(12, 30, 0));

        await clock.WaitForTimerAsync().ConfigureAwait(false);
        clock.MoveToAndFireEarly(_start.AddMinutes(30).AddMilliseconds(-1));
        await clock.WaitForTimerAsync().ConfigureAwait(false);
        Assert.AreEqual(0, job.Runs);

        clock.MoveTo(_start.AddMinutes(30));
        await job.WaitForRunAsync().ConfigureAwait(false);
        await clock.WaitForTimerAsync().ConfigureAwait(false);
        clock.MoveToAndFireEarly(_start.AddMinutes(30));
        await clock.WaitForTimerAsync().ConfigureAwait(false);
        Assert.AreEqual(1, job.Runs);

        await StopAsync(scheduler).ConfigureAwait(false);
    }

    /// <summary>
    /// The same instance runs every week at the same local time, also across a daylight saving change
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task AddWeeklyJobRunsEveryWeekAtTheSameTime()
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 3, 18, 21, 0, 0, TimeSpan.FromHours(1)), _timeZone);
        var scheduler = new JobScheduler(clock);
        var job = new TestJob();

        scheduler.AddWeeklyJob(job, DayOfWeek.Wednesday, new TimeSpan(20, 0, 0));

        await AssertNextRunAsync(clock, job, new DateTimeOffset(2026, 3, 25, 20, 0, 0, TimeSpan.FromHours(1))).ConfigureAwait(false);
        await AssertNextRunAsync(clock, job, new DateTimeOffset(2026, 4, 1, 20, 0, 0, TimeSpan.FromHours(2))).ConfigureAwait(false);
        await AssertNextRunAsync(clock, job, new DateTimeOffset(2026, 4, 8, 20, 0, 0, TimeSpan.FromHours(2))).ConfigureAwait(false);

        await StopAsync(scheduler).ConfigureAwait(false);
    }

    /// <summary>
    /// A weekly reminder is posted at the post time and deleted at the deletion time, also from the second week on
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>The jobs themselves fail, because there is no service provider container. Only their due times matter.</remarks>
    [TestMethod]
    public async Task AddWeeklyReminderRepeatsPostAndDeletionAtTheirOwnTimes()
    {
        var clock = new ManualTimeProvider(_start, _timeZone);
        var scheduler = new JobScheduler(clock);

        scheduler.AddWeeklyReminder(1, DayOfWeek.Thursday, new TimeSpan(12, 10, 0), new TimeSpan(12, 20, 0));

        await WaitForBothTimersAsync().ConfigureAwait(false);
        CollectionAssert.AreEqual(new[] { _start.AddMinutes(10), _start.AddMinutes(20) }, clock.DueTimes);

        // Both jobs run and wait for the second week
        clock.MoveTo(_start.AddMinutes(20));
        await WaitForBothTimersAsync().ConfigureAwait(false);

        // Shortly before the runs of the second week, the timers are due at the actual times of the runs
        clock.MoveTo(_start.AddDays(7));
        await WaitForBothTimersAsync().ConfigureAwait(false);
        CollectionAssert.AreEqual(new[] { _start.AddDays(7).AddMinutes(10), _start.AddDays(7).AddMinutes(20) }, clock.DueTimes);

        await StopAsync(scheduler).ConfigureAwait(false);

        async Task WaitForBothTimersAsync()
        {
            await clock.WaitForTimerAsync().ConfigureAwait(false);
            await clock.WaitForTimerAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// A daily or weekly job does not run again for the same day if the clock is set back during the run
    /// </summary>
    /// <param name="isWeekly">Weekly instead of daily job</param>
    /// <param name="expectedDays">Expected days between the runs</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    [DataRow(false, 1)]
    [DataRow(true, 7)]
    public async Task ClockSetBackDoesNotRepeatRun(bool isWeekly, int expectedDays)
    {
        var clock = new ManualTimeProvider(_start, _timeZone);
        var isClockSetBack = false;
        var job = new TestJob
                  {
                      OnExecute = () =>
                                  {
                                      if (isClockSetBack == false)
                                      {
                                          isClockSetBack = true;

                                          clock.MoveTo(_start);
                                      }

                                      return Task.CompletedTask;
                                  }
                  };

        var serviceProvider = CreateServiceProvider(_ => job);

        await using (serviceProvider.ConfigureAwait(false))
        {
            var scheduler = await CreateSchedulerAsync(clock, serviceProvider).ConfigureAwait(false);
            var timeOfDay = new TimeSpan(12, 30, 0);

            if (isWeekly)
            {
                scheduler.AddWeeklyJob(job, DayOfWeek.Thursday, timeOfDay);
            }
            else
            {
                scheduler.AddDailyJob<TestJob>(timeOfDay);
            }

            await AssertNextRunAsync(clock, job, _start.AddMinutes(30)).ConfigureAwait(false);
            await AssertNextRunAsync(clock, job, _start.AddMinutes(30).AddDays(expectedDays)).ConfigureAwait(false);

            await StopAsync(scheduler).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// A daily job runs once on the days of both daylight saving changes
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task AddDailyJobRunsOncePerDayAcrossDaylightSavingChanges()
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 3, 29, 0, 0, 0, TimeSpan.FromHours(1)), _timeZone);
        var job = new TestJob();

        var serviceProvider = CreateServiceProvider(_ => job);

        await using (serviceProvider.ConfigureAwait(false))
        {
            var scheduler = await CreateSchedulerAsync(clock, serviceProvider).ConfigureAwait(false);

            scheduler.AddDailyJob<TestJob>(new TimeSpan(2, 0, 0));

            await AssertNextRunAsync(clock, job, new DateTimeOffset(2026, 3, 29, 3, 0, 0, TimeSpan.FromHours(2))).ConfigureAwait(false);
            await AssertNextRunAsync(clock, job, new DateTimeOffset(2026, 3, 30, 2, 0, 0, TimeSpan.FromHours(2))).ConfigureAwait(false);

            // Skip the summer, the missed runs are not repeated
            await clock.WaitForTimerAsync().ConfigureAwait(false);
            clock.MoveTo(new DateTimeOffset(2026, 10, 25, 1, 0, 0, TimeSpan.FromHours(2)));
            await job.WaitForRunAsync().ConfigureAwait(false);

            await AssertNextRunAsync(clock, job, new DateTimeOffset(2026, 10, 25, 2, 0, 0, TimeSpan.FromHours(2))).ConfigureAwait(false);
            await AssertNextRunAsync(clock, job, new DateTimeOffset(2026, 10, 26, 2, 0, 0, TimeSpan.FromHours(1))).ConfigureAwait(false);

            await StopAsync(scheduler).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// An interval job starts after one interval, never overlaps with itself, and keeps its rhythm
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task AddIntervalJobDoesNotOverlap()
    {
        var clock = new ManualTimeProvider(_start, _timeZone);
        var release = new TaskCompletionSource();
        var job = new TestJob
                  {
                      OnExecute = () => release.Task
                  };

        var serviceProvider = CreateServiceProvider(_ => job);

        await using (serviceProvider.ConfigureAwait(false))
        {
            var scheduler = await CreateSchedulerAsync(clock, serviceProvider).ConfigureAwait(false);

            scheduler.AddIntervalJob<TestJob>(TimeSpan.FromSeconds(20));

            await AssertNextRunAsync(clock, job, _start.AddSeconds(20)).ConfigureAwait(false);

            // Nothing can start another run while no timer is pending
            clock.MoveTo(_start.AddSeconds(70));
            Assert.AreEqual(0, clock.PendingTimers);
            Assert.AreEqual(1, job.Runs);

            release.SetResult();

            await AssertNextRunAsync(clock, job, _start.AddSeconds(80)).ConfigureAwait(false);
            await AssertNextRunAsync(clock, job, _start.AddSeconds(100)).ConfigureAwait(false);

            await StopAsync(scheduler).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Each run of a job added by type has its own scope, which is disposed after the run together with the job
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task JobAddedByTypeHasItsOwnScopePerRun()
    {
        var clock = new ManualTimeProvider(_start, _timeZone);
        var events = new ConcurrentQueue<string>();
        var scopes = new List<object>();

        var serviceProvider = CreateServiceProvider(provider =>
                                                    {
                                                        scopes.Add(provider.GetRequiredService<object>());

                                                        return new TestJob
                                                               {
                                                                   OnExecute = async () =>
                                                                               {
                                                                                   await Task.Yield();

                                                                                   events.Enqueue("executed");
                                                                               },
                                                                   OnDispose = () => events.Enqueue("disposed")
                                                               };
                                                    });

        await using (serviceProvider.ConfigureAwait(false))
        {
            var scheduler = await CreateSchedulerAsync(clock, serviceProvider).ConfigureAwait(false);

            scheduler.AddIntervalJob<TestJob>(TimeSpan.FromSeconds(20));

            await clock.WaitForTimerAsync().ConfigureAwait(false);
            clock.MoveTo(_start.AddSeconds(20));
            await clock.WaitForTimerAsync().ConfigureAwait(false);
            clock.MoveTo(_start.AddSeconds(40));
            await clock.WaitForTimerAsync().ConfigureAwait(false);

            CollectionAssert.AreEqual(new[] { "executed", "disposed", "executed", "disposed" }, events.ToArray());
            Assert.HasCount(2, scopes.Distinct().ToList());

            await StopAsync(scheduler).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// A failure while creating, executing, or disposing a job does not stop later runs
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task FailuresDoNotStopLaterRuns()
    {
        var clock = new ManualTimeProvider(_start, _timeZone);
        var lastJob = new TestJob();
        var jobs = new Queue<Func<TestJob>>([
                                                () => throw new InvalidOperationException("Creation"),
                                                () => new TestJob
                                                      {
                                                          OnExecute = () => throw new InvalidOperationException("Synchronous execution")
                                                      },
                                                () => new TestJob
                                                      {
                                                          OnExecute = () => Task.FromException(new InvalidOperationException("Execution"))
                                                      },
                                                () => new TestJob
                                                      {
                                                          OnDispose = () => throw new InvalidOperationException("Disposal")
                                                      },
                                                () => lastJob
                                            ]);

        var serviceProvider = CreateServiceProvider(_ => jobs.Dequeue()());

        await using (serviceProvider.ConfigureAwait(false))
        {
            var scheduler = await CreateSchedulerAsync(clock, serviceProvider).ConfigureAwait(false);

            scheduler.AddIntervalJob<TestJob>(TimeSpan.FromSeconds(20));

            for (var run = 1; run <= 5; run++)
            {
                await clock.WaitForTimerAsync().ConfigureAwait(false);
                clock.MoveTo(_start.AddSeconds(20 * run));
            }

            await lastJob.WaitForRunAsync().ConfigureAwait(false);
            await StopAsync(scheduler).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The shutdown ends waiting jobs at once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task ShutdownEndsWaitingJobs()
    {
        var clock = new ManualTimeProvider(_start, _timeZone);
        var scheduler = new JobScheduler(clock);
        var job = new TestJob();

        scheduler.AddJob(job, _start.DateTime.AddMinutes(1));

        await clock.WaitForTimerAsync().ConfigureAwait(false);
        await StopAsync(scheduler).ConfigureAwait(false);

        Assert.AreEqual(0, clock.PendingTimers);
        Assert.AreEqual(0, job.Runs);
    }

    /// <summary>
    /// The shutdown waits for a running job, and jobs added in the meantime or later are ignored
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [TestMethod]
    public async Task ShutdownWaitsForRunningJobAndIgnoresNewJobs()
    {
        var clock = new ManualTimeProvider(_start, _timeZone);
        var scheduler = new JobScheduler(clock);
        var release = new TaskCompletionSource();
        var ignoredJob = new TestJob();
        var isCompleted = false;
        var job = new TestJob
                  {
                      OnExecute = async () =>
                                  {
                                      await release.Task.ConfigureAwait(false);

                                      scheduler.AddJob(ignoredJob, _start.DateTime);

                                      isCompleted = true;
                                  }
                  };

        scheduler.AddJob(job, _start.DateTime);
        await job.WaitForRunAsync().ConfigureAwait(false);

        var stopTask = StopAsync(scheduler);

        Assert.IsFalse(stopTask.IsCompleted);

        release.SetResult();
        await stopTask.ConfigureAwait(false);

        Assert.IsTrue(isCompleted);

        scheduler.AddJob(ignoredJob, _start.DateTime);

        // Waits for all jobs which have been started
        await StopAsync(scheduler).ConfigureAwait(false);

        Assert.AreEqual(0, ignoredJob.Runs);
    }

    /// <summary>
    /// Moves the clock to the expected time of the next run and checks that the job starts then, but not earlier
    /// </summary>
    /// <param name="clock">Clock</param>
    /// <param name="job">Job</param>
    /// <param name="expected">Expected time</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task AssertNextRunAsync(ManualTimeProvider clock, TestJob job, DateTimeOffset expected)
    {
        var previousRuns = job.Runs;

        await clock.WaitForTimerAsync().ConfigureAwait(false);
        clock.MoveToAndFireEarly(expected.AddMilliseconds(-1));

        // A new timer proves that the job has not been started
        await clock.WaitForTimerAsync().ConfigureAwait(false);
        Assert.AreEqual(previousRuns, job.Runs);

        clock.MoveTo(expected);
        await job.WaitForRunAsync().ConfigureAwait(false);
        Assert.AreEqual(previousRuns + 1, job.Runs);
    }

    /// <summary>
    /// Shuts the scheduler down
    /// </summary>
    /// <param name="scheduler">Scheduler</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static Task StopAsync(JobScheduler scheduler)
    {
        return scheduler.DisposeAsync()
                        .AsTask()
                        .WaitAsync(TimeSpan.FromSeconds(30));
    }

    /// <summary>
    /// Creates a service provider for a job added by type
    /// </summary>
    /// <param name="createJob">Creates the job</param>
    /// <returns>Service provider</returns>
    private static ServiceProvider CreateServiceProvider(Func<IServiceProvider, TestJob> createJob)
    {
        return new ServiceCollection().AddSingleton<LocalizationService>()
                                      .AddScoped<object>()
                                      .AddTransient(createJob)
                                      .BuildServiceProvider();
    }

    /// <summary>
    /// Creates a scheduler which resolves jobs from the service provider
    /// </summary>
    /// <param name="clock">Clock</param>
    /// <param name="serviceProvider">Service provider</param>
    /// <returns>Scheduler</returns>
    private static async Task<JobScheduler> CreateSchedulerAsync(ManualTimeProvider clock, IServiceProvider serviceProvider)
    {
        var scheduler = new JobScheduler(clock);

        await scheduler.Initialize(serviceProvider).ConfigureAwait(false);

        return scheduler;
    }

    #endregion // Methods
}