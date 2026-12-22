using System.Threading;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Calendar;
using Scruffy.Data.Entity.Repositories.Raid;
using Scruffy.Data.Entity.Repositories.Reminder;
using Scruffy.Data.Enumerations.General;
using Scruffy.Services.Calendar.Jobs;
using Scruffy.Services.Debug.Jobs;
using Scruffy.Services.Guild.Jobs;
using Scruffy.Services.Raid.Jobs;
using Scruffy.Services.Reminder.Jobs;

namespace Scruffy.Services.Core.JobScheduler;

/// <summary>
/// Scheduling jobs
/// </summary>
public sealed class JobScheduler : SingletonLocatedServiceBase,
                                   IAsyncDisposable
{
    #region Fields

    /// <summary>
    /// Maximum duration of a single timer
    /// </summary>
    /// <remarks>Timers are limited to about 49 days. The much shorter limit additionally picks up adjustments of the system clock.</remarks>
    private static readonly TimeSpan _maximumDelay = TimeSpan.FromHours(1);

    /// <summary>
    /// Time provider
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Synchronizes adding jobs with the shutdown
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Loops of all jobs which are waiting or running
    /// </summary>
    private readonly HashSet<Task> _loops = [];

    /// <summary>
    /// Signals the shutdown
    /// </summary>
    private readonly CancellationTokenSource _shutdown = new();

    /// <summary>
    /// Scope factory
    /// </summary>
    private IServiceScopeFactory _scopeFactory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    public JobScheduler()
        : this(TimeProvider.System)
    {
    }

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="timeProvider">Time provider</param>
    public JobScheduler(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Starting the job server
    /// </summary>
    /// <returns>A task that represents the asynchronous dispose operation</returns>
    public async Task StartAsync()
    {
        // Do not block the caller while the schedule is read from the database
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
#if RELEASE

        // Daily
        AddDailyJob<CalendarRefreshJob>(new TimeSpan(0, 0, 0));
        AddDailyJob<LogOverviewJob>(new TimeSpan(1, 0, 0));
        AddDailyJob<GuildRankingBatchJob>(new TimeSpan(0, 10, 0));

        if (string.IsNullOrWhiteSpace(ConfigurationService.GetEntry("SCRUFFY_DB_BACKUP_DIRECTORY")) == false)
        {
            AddDailyJob<BackupJob>(new TimeSpan(2, 0, 0));
        }

        // Guild
        AddIntervalJob<GuildLogImportJob>(TimeSpan.FromSeconds(20));

        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            // one tine reminders
            var oneTimeReminders = await dbFactory.GetRepository<OneTimeReminderRepository>()
                                                  .GetQuery()
                                                  .Where(obj => obj.IsExecuted == false)
                                                  .Select(obj => new
                                                                 {
                                                                     obj.Id,
                                                                     obj.TimeStamp
                                                                 })
                                                  .ToListAsync()
                                                  .ConfigureAwait(false);

            foreach (var oneTimeReminder in oneTimeReminders)
            {
                AddOneTimeReminder(oneTimeReminder.TimeStamp, oneTimeReminder.Id);
            }

            // weekly reminders
            var weeklyReminders = await dbFactory.GetRepository<WeeklyReminderRepository>()
                                                 .GetQuery()
                                                 .Select(obj => new
                                                                {
                                                                    obj.Id,
                                                                    obj.DayOfWeek,
                                                                    obj.PostTime,
                                                                    obj.DeletionTime
                                                                })
                                                 .ToListAsync()
                                                 .ConfigureAwait(false);

            foreach (var weeklyReminder in weeklyReminders)
            {
                AddWeeklyReminder(weeklyReminder.Id, weeklyReminder.DayOfWeek, weeklyReminder.PostTime, weeklyReminder.DeletionTime);
            }

            // calendar reminders
            var from = DateTime.Today;
            var to = DateTime.Today.AddDays(1);

            foreach (var entry in dbFactory.GetRepository<CalendarAppointmentRepository>()
                                           .GetQuery()
                                           .Where(obj => obj.TimeStamp > from
                                                         && obj.TimeStamp < to
                                                         && obj.CalendarAppointmentTemplate.ReminderTime != null)
                                           .Select(obj => new
                                                          {
                                                              obj.Id,
                                                              obj.CalendarAppointmentTemplate.ReminderTime,
                                                              obj.TimeStamp,
                                                              obj.DiscordMessageId
                                                          })
                                           .ToList())
            {
                if (entry.DiscordMessageId == null
                    && entry.TimeStamp > DateTime.Now
                    && entry.ReminderTime != null)
                {
                    AddJob(new CalendarReminderPostJob(entry.Id), DateTime.Today.Add(entry.ReminderTime.Value));
                }

                AddJob(new CalendarReminderDeletionJob(entry.Id), entry.TimeStamp);
            }

            // raid
            foreach (var appointment in dbFactory.GetRepository<RaidAppointmentRepository>()
                                                 .GetQuery()
                                                 .Where(obj => obj.IsCommitted == false)
                                                 .Select(obj => new
                                                                {
                                                                    obj.ConfigurationId,
                                                                    obj.TimeStamp,
                                                                    obj.Deadline
                                                                }))
            {
                AddJob(new RaidMessageRefreshJob(appointment.ConfigurationId), appointment.Deadline);
                AddJob(new RaidMessageRefreshJob(appointment.ConfigurationId), appointment.TimeStamp);
            }
        }
#endif
    }

    /// <summary>
    /// Adding a one time reminder
    /// </summary>
    /// <param name="timeStamp">Timestamp</param>
    /// <param name="id">Database id of the entity</param>
    public void AddOneTimeReminder(DateTime timeStamp, long id)
    {
        AddJob(new OneTimeReminderJob(id), timeStamp);
    }

    /// <summary>
    /// Adding a weekly reminder
    /// </summary>
    /// <param name="id">Id of the reminder</param>
    /// <param name="dayOfWeek">Day of the week</param>
    /// <param name="postTime">Post time</param>
    /// <param name="deletionTime">Deletion time</param>
    public void AddWeeklyReminder(long id, DayOfWeek dayOfWeek, TimeSpan postTime, TimeSpan deletionTime)
    {
        AddWeeklyJob(new WeeklyReminderPostJob(id), dayOfWeek, postTime);
        AddWeeklyJob(new WeeklyReminderDeletionJob(id), dayOfWeek, deletionTime);
    }

    /// <summary>
    /// Add a job which runs once
    /// </summary>
    /// <param name="job">Job</param>
    /// <param name="timeStamp">Local time to run the job. The job runs immediately if it is in the past.</param>
    public void AddJob(IAsyncJob job, DateTime timeStamp)
    {
        StartLoop(job.GetType().Name,
                  job.ExecuteAsync,
                  JobSchedule.GetSingleRun(timeStamp, _timeProvider.LocalTimeZone),
                  null);
    }

    /// <summary>
    /// Add a job which runs every week
    /// </summary>
    /// <param name="job">Job</param>
    /// <param name="dayOfWeek">Local day of the week</param>
    /// <param name="timeOfDay">Local time of day</param>
    public void AddWeeklyJob(IAsyncJob job, DayOfWeek dayOfWeek, TimeSpan timeOfDay)
    {
        StartLoop(job.GetType().Name,
                  job.ExecuteAsync,
                  GetNextRun(_timeProvider.GetUtcNow()),
                  (previousRun, now) => GetNextRun(previousRun > now ? previousRun : now));

        DateTimeOffset GetNextRun(DateTimeOffset after)
        {
            return JobSchedule.GetNextWeeklyRun(after, dayOfWeek, timeOfDay, _timeProvider.LocalTimeZone);
        }
    }

    /// <summary>
    /// Add a job which runs every day
    /// </summary>
    /// <typeparam name="T">Type of the job, resolved from a new scope for each run</typeparam>
    /// <param name="timeOfDay">Local time of day</param>
    public void AddDailyJob<T>(TimeSpan timeOfDay)
        where T : IAsyncJob
    {
        StartLoop(typeof(T).Name,
                  ExecuteInScopeAsync<T>,
                  GetNextRun(_timeProvider.GetUtcNow()),
                  (previousRun, now) => GetNextRun(previousRun > now ? previousRun : now));

        DateTimeOffset GetNextRun(DateTimeOffset after)
        {
            return JobSchedule.GetNextDailyRun(after, timeOfDay, _timeProvider.LocalTimeZone);
        }
    }

    /// <summary>
    /// Add a job which runs in a fixed interval, for the first time after one interval
    /// </summary>
    /// <typeparam name="T">Type of the job, resolved from a new scope for each run</typeparam>
    /// <param name="interval">Interval. Runs which become due while the job is still running are skipped.</param>
    public void AddIntervalJob<T>(TimeSpan interval)
        where T : IAsyncJob
    {
        StartLoop(typeof(T).Name,
                  ExecuteInScopeAsync<T>,
                  _timeProvider.GetUtcNow() + interval,
                  (previousRun, now) => JobSchedule.GetNextIntervalRun(previousRun, now, interval));
    }

    /// <summary>
    /// Starts the loop of a job, unless the scheduler is shut down
    /// </summary>
    /// <param name="jobName">Name of the job</param>
    /// <param name="execute">Executes the job</param>
    /// <param name="firstRun">First run</param>
    /// <param name="getNextRun">Get the next run from the previous run and the current time; <c>null</c> if the job runs once</param>
    private void StartLoop(string jobName, Func<Task> execute, DateTimeOffset firstRun, Func<DateTimeOffset, DateTimeOffset, DateTimeOffset> getNextRun)
    {
        lock (_lock)
        {
            if (_shutdown.IsCancellationRequested)
            {
                return;
            }

            var loop = Task.Run(() => RunLoopAsync(jobName, execute, firstRun, getNextRun));

            _loops.Add(loop);

            loop.ContinueWith(RemoveLoop, TaskScheduler.Default);
        }
    }

    /// <summary>
    /// Removes a completed loop
    /// </summary>
    /// <param name="loop">Loop</param>
    private void RemoveLoop(Task loop)
    {
        lock (_lock)
        {
            _loops.Remove(loop);
        }
    }

    /// <summary>
    /// Waits for the runs of a job and executes them one after the other
    /// </summary>
    /// <param name="jobName">Name of the job</param>
    /// <param name="execute">Executes the job</param>
    /// <param name="firstRun">First run</param>
    /// <param name="getNextRun">Get the next run from the previous run and the current time; <c>null</c> if the job runs once</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task RunLoopAsync(string jobName, Func<Task> execute, DateTimeOffset firstRun, Func<DateTimeOffset, DateTimeOffset, DateTimeOffset> getNextRun)
    {
        DateTimeOffset? nextRun = firstRun;

        while (nextRun != null
               && await WaitUntilAsync(nextRun.Value).ConfigureAwait(false))
        {
            try
            {
                await execute().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogFailure(jobName, ex);
            }

            nextRun = getNextRun?.Invoke(nextRun.Value, _timeProvider.GetUtcNow());
        }
    }

    /// <summary>
    /// Waits until the given point in time
    /// </summary>
    /// <param name="dueTime">Point in time</param>
    /// <returns><c>false</c> if the scheduler is shut down</returns>
    private async Task<bool> WaitUntilAsync(DateTimeOffset dueTime)
    {
        while (_shutdown.IsCancellationRequested == false)
        {
            // Checked again after each timer, because a timer may fire slightly early
            var remaining = dueTime - _timeProvider.GetUtcNow();

            if (remaining <= TimeSpan.Zero)
            {
                return true;
            }

            var delay = remaining < _maximumDelay ? remaining : _maximumDelay;

            // Timers ignore fractions of a millisecond
            await Task.Delay(TimeSpan.FromMilliseconds(Math.Ceiling(delay.TotalMilliseconds)), _timeProvider, _shutdown.Token)
                      .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        return false;
    }

    /// <summary>
    /// Executes a job in its own scope, which also disposes the job
    /// </summary>
    /// <typeparam name="T">Type of the job</typeparam>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ExecuteInScopeAsync<T>()
        where T : IAsyncJob
    {
        var scope = _scopeFactory.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            await scope.ServiceProvider
                       .GetRequiredService<T>()
                       .ExecuteAsync()
                       .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Logs a failed run
    /// </summary>
    /// <param name="jobName">Name of the job</param>
    /// <param name="exception">Exception</param>
    private void LogFailure(string jobName, Exception exception)
    {
        try
        {
            LoggingService.AddJobLogEntry(LogEntryLevel.CriticalError, jobName, exception.Message, null, exception);
        }
        catch (Exception ex)
        {
            // A failure of the logging must not end the loop of the job
            Console.Error.WriteLine($"{jobName}: {exception}{Environment.NewLine}{ex}");
        }
    }

    #endregion // Methods

    #region SingletonLocatedServiceBase

    /// <inheritdoc/>
    public override async Task Initialize(IServiceProvider serviceProvider)
    {
        _scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();

        await base.Initialize(serviceProvider)
                  .ConfigureAwait(false);
    }

    #endregion // SingletonLocatedServiceBase

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        Task[] loops;

        lock (_lock)
        {
            _shutdown.Cancel();

            loops = [.. _loops];
        }

        await Task.WhenAll(loops).ConfigureAwait(false);
    }

    #endregion // IAsyncDisposable
}