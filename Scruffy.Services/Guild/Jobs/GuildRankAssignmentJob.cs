using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Guild;
using Scruffy.Data.Entity.Repositories.GuildWars2.Account;
using Scruffy.Data.Entity.Repositories.GuildWars2.Guild;
using Scruffy.Data.Entity.Tables.Guild;
using Scruffy.Data.Entity.Tables.GuildWars2.Account;
using Scruffy.Data.Services.Guild;
using Scruffy.Services.Core;
using Scruffy.Services.Core.JobScheduler;

namespace Scruffy.Services.Guild.Jobs;

/// <summary>
/// Rank assignment job
/// </summary>
public class GuildRankAssignmentJob : LocatedAsyncJob
{
    #region Fields

    /// <summary>
    /// Repository factory
    /// </summary>
    private readonly RepositoryFactory _repositoryFactory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="repositoryFactory">Repository factory</param>
    public GuildRankAssignmentJob(RepositoryFactory repositoryFactory)
    {
        _repositoryFactory = repositoryFactory;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Move the assignment of a user one step towards the determined rank
    /// </summary>
    /// <param name="assignment">Assignment to be refreshed</param>
    /// <param name="guildId">Id of the guild</param>
    /// <param name="user">User</param>
    /// <param name="targetRank">Determined rank</param>
    /// <param name="ranks">Ranks of the guild</param>
    /// <param name="inactiveRankId">Id of the rank for inactive users</param>
    /// <param name="loginQuery">Daily logins</param>
    /// <param name="userConfigurations">User configurations</param>
    /// <param name="inactivityLimit">Users without a login since this date are inactive</param>
    private static void RefreshAssignment(GuildRankAssignmentEntity assignment,
                                          long guildId,
                                          GuildRankAssignmentUserData user,
                                          GuildRankAssignmentData targetRank,
                                          List<GuildRankDistributionData> ranks,
                                          int inactiveRankId,
                                          IQueryable<GuildWarsAccountDailyLoginCheckEntity> loginQuery,
                                          IQueryable<GuildUserConfigurationEntity> userConfigurations,
                                          DateTime inactivityLimit)
    {
        assignment.GuildId = guildId;
        assignment.UserId = user.UserId;

        var isAssignmentAllowed = true;

        if (assignment.RankId == inactiveRankId)
        {
            isAssignmentAllowed = loginQuery.Any(obj2 => obj2.Account.UserId == assignment.UserId
                                                         && obj2.Date > inactivityLimit)
                                  || userConfigurations.Any(userConfiguration => userConfiguration.UserId == assignment.UserId
                                                                                 && userConfiguration.GuildId == guildId
                                                                                 && userConfiguration.IsInactive);
        }

        if (isAssignmentAllowed)
        {
            var oldRank = ranks.FirstOrDefault(obj2 => obj2.Id == user.CurrentRankId);

            if (oldRank == null)
            {
                assignment.RankId = ranks.OrderByDescending(obj2 => obj2.Order)
                                         .Select(obj2 => obj2.Id)
                                         .FirstOrDefault();
            }
            else if (Math.Abs(oldRank.Order - targetRank.Order) > 1)
            {
                var nextOrder = targetRank.Order > oldRank.Order
                                    ? oldRank.Order + 1
                                    : oldRank.Order - 1;

                assignment.RankId = ranks.Where(obj2 => obj2.Order == nextOrder)
                                         .Select(obj2 => obj2.Id)
                                         .FirstOrDefault();
            }
            else
            {
                assignment.RankId = targetRank.RankId;
            }

            assignment.TimeStamp = DateTime.Now;
        }
    }

    /// <summary>
    /// Assign the ranks according to the points of the users
    /// </summary>
    /// <param name="guildId">Id of the guild</param>
    /// <param name="users">Users ordered by points</param>
    /// <param name="ranks">Ranks of the guild</param>
    /// <param name="loginQuery">Daily logins</param>
    /// <param name="userConfigurations">User configurations</param>
    /// <param name="inactivityLimit">Users without a login since this date are inactive</param>
    private void AssignRanks(long guildId,
                             List<GuildRankAssignmentUserData> users,
                             List<GuildRankDistributionData> ranks,
                             IQueryable<GuildWarsAccountDailyLoginCheckEntity> loginQuery,
                             IQueryable<GuildUserConfigurationEntity> userConfigurations,
                             DateTime inactivityLimit)
    {
        var ranksStack = new Stack<GuildRankAssignmentData>(ranks.Select(obj => new GuildRankAssignmentData
                                                                                {
                                                                                    RankId = obj.Id,
                                                                                    Order = obj.Order,
                                                                                    Slots = (int)Math.Round(obj.Percentage * users.Count, MidpointRounding.AwayFromZero)
                                                                                }));

        var inactiveRankId = ranks.OrderByDescending(obj2 => obj2.Order)
                                  .Select(obj2 => obj2.Id)
                                  .FirstOrDefault();

        var currentAssignment = ranksStack.Peek();

        foreach (var user in users)
        {
            if (currentAssignment.Slots <= 0
                && ranks.Count > 0)
            {
                currentAssignment = ranksStack.Pop();
                currentAssignment = ranksStack.Peek();
            }

            if (user.CurrentRankId != currentAssignment.RankId
                && (user.CurrentRankAssignment == null
                    || DateTime.Now - user.CurrentRankAssignment > TimeSpan.FromDays(7)))
            {
                if (_repositoryFactory.GetRepository<GuildRankAssignmentRepository>()
                                      .AddOrRefresh(obj => obj.UserId == user.UserId
                                                           && obj.GuildId == guildId,
                                                    obj => RefreshAssignment(obj, guildId, user, currentAssignment, ranks, inactiveRankId, loginQuery, userConfigurations, inactivityLimit)) == false)
                {
                    LoggingService.AddServiceLogEntry(Data.Enumerations.General.LogEntryLevel.Error, nameof(GuildRankAssignmentJob), "Assignment failed", null, _repositoryFactory.LastError);
                }
            }

            --currentAssignment.Slots;
        }
    }

    /// <summary>
    /// Assign the lowest rank to inactive users
    /// </summary>
    /// <param name="guildId">Id of the guild</param>
    /// <param name="today">Current date</param>
    /// <param name="ranks">Ranks of the guild</param>
    /// <param name="accountsQuery">Accounts</param>
    /// <param name="loginQuery">Daily logins</param>
    /// <param name="userConfigurations">User configurations</param>
    /// <param name="inactivityLimit">Users without a login since this date are inactive</param>
    private void AssignInactiveUsers(long guildId,
                                     DateTime today,
                                     List<GuildRankDistributionData> ranks,
                                     IQueryable<GuildWarsAccountEntity> accountsQuery,
                                     IQueryable<GuildWarsAccountDailyLoginCheckEntity> loginQuery,
                                     IQueryable<GuildUserConfigurationEntity> userConfigurations,
                                     DateTime inactivityLimit)
    {
        var rankAssignmentQuery = _repositoryFactory.GetRepository<GuildRankAssignmentRepository>()
                                                    .GetQuery()
                                                    .Select(obj => obj);

        var lastRankId = ranks.OrderByDescending(obj2 => obj2.Order)
                              .Select(obj2 => obj2.Id)
                              .Skip(1)
                              .FirstOrDefault();

        var assignmentLimit = DateTime.Now.AddDays(-7);

        foreach (var userId in _repositoryFactory.GetRepository<GuildWarsGuildHistoricMemberRepository>()
                                                 .GetQuery()
                                                 .Where(obj => obj.GuildId == guildId
                                                               && obj.Date == today)
                                                 .Join(accountsQuery,
                                                       obj => obj.Name,
                                                       obj => obj.Name,
                                                       (obj1, obj2) => new
                                                                       {
                                                                           obj2.UserId,
                                                                           obj2.Name
                                                                       })
                                                 .Join(loginQuery.DefaultIfEmpty(),
                                                       obj => obj.Name,
                                                       obj => obj.Name,
                                                       (obj1, obj2) => new
                                                                       {
                                                                           obj1.UserId,
                                                                           LastLogin = (DateTime?)obj2.Date
                                                                       })
                                                 .Join(rankAssignmentQuery,
                                                       obj => obj.UserId,
                                                       obj => obj.UserId,
                                                       (obj1, obj2) => new
                                                                       {
                                                                           obj1.UserId,
                                                                           obj1.LastLogin,
                                                                           obj2.RankId,
                                                                           obj2.TimeStamp
                                                                       })
                                                 .GroupBy(obj => obj.UserId)
                                                 .Select(obj => new
                                                                {
                                                                    UserId = obj.Key,
                                                                    RankId = obj.Max(obj2 => obj2.RankId),
                                                                    AssignmentTimeStamp = obj.Max(obj2 => obj2.TimeStamp),
                                                                    LastLogin = obj.Max(obj2 => obj2.LastLogin)
                                                                })
                                                 .Where(obj => obj.RankId == lastRankId
                                                               && obj.LastLogin < inactivityLimit
                                                               && assignmentLimit > obj.AssignmentTimeStamp
                                                               && userConfigurations.Any(obj2 => obj2.UserId == obj.UserId
                                                                                                 && obj2.GuildId == guildId
                                                                                                 && obj2.IsInactive) == false)
                                                 .Select(obj => obj.UserId)
                                                 .ToList())
        {
            _repositoryFactory.GetRepository<GuildRankAssignmentRepository>()
                              .AddOrRefresh(obj => obj.UserId == userId
                                                   && obj.GuildId == guildId,
                                            obj =>
                                            {
                                                obj.GuildId = guildId;
                                                obj.UserId = userId;
                                                obj.RankId = ranks.OrderByDescending(obj2 => obj2.Order)
                                                                  .Select(obj2 => obj2.Id)
                                                                  .FirstOrDefault();
                                                obj.TimeStamp = DateTime.Now;
                                            });
        }
    }

    #endregion // Methods

    #region LocatedAsyncJob

    /// <inheritdoc/>
    public override Task ExecuteOverrideAsync()
    {
        var today = DateTime.Today;
        var limit = DateTime.Today.AddDays(-63);

        foreach (var guildId in _repositoryFactory.GetRepository<GuildRepository>()
                                                  .GetQuery()
                                                  .Select(obj => obj.Id)
                                                  .ToList())
        {
            var userConfigurations = _repositoryFactory.GetRepository<GuildUserConfigurationRepository>()
                                                       .GetQuery()
                                                       .Select(obj => obj);

            var guildMemberQuery = _repositoryFactory.GetRepository<GuildWarsGuildHistoricMemberRepository>()
                                                     .GetQuery()
                                                     .Select(obj => obj);

            var accountsQuery = _repositoryFactory.GetRepository<GuildWarsAccountRepository>()
                                                  .GetQuery()
                                                  .Select(obj => obj);

            var rankAssignments = _repositoryFactory.GetRepository<GuildRankAssignmentRepository>()
                                                    .GetQuery()
                                                    .Select(obj => obj);

            var loginQuery = _repositoryFactory.GetRepository<GuildWarsAccountDailyLoginCheckRepository>()
                                               .GetQuery()
                                               .Select(obj => obj);

            var inactivityLimit = DateTime.Today.AddMonths(-1);

            var users = _repositoryFactory.GetRepository<GuildRankCurrentPointsRepository>()
                                          .GetQuery()
                                          .Where(obj => obj.Date >= limit
                                                        && obj.Date < today
                                                        && obj.GuildId == guildId
                                                        && accountsQuery.Any(obj2 => obj2.UserId == obj.UserId
                                                                                     && guildMemberQuery.Any(obj3 => obj3.Name == obj2.Name
                                                                                                                     && obj3.GuildId == obj.GuildId
                                                                                                                     && obj3.Date == today))
                                                        && userConfigurations.Any(obj2 => obj2.UserId == obj.UserId
                                                                                          && obj2.GuildId == guildId
                                                                                          && obj2.IsFixedRank) == false)
                                          .GroupBy(obj => obj.UserId)
                                          .Select(obj => new GuildRankAssignmentUserData
                                                         {
                                                             UserId = obj.Key,
                                                             Points = obj.Sum(obj2 => obj2.Points),
                                                             CurrentRankId = rankAssignments.Where(obj2 => obj2.GuildId == guildId
                                                                                                           && obj2.UserId == obj.Key)
                                                                                            .Select(obj2 => (int?)obj2.RankId)
                                                                                            .FirstOrDefault(),
                                                             CurrentRankAssignment = rankAssignments.Where(obj2 => obj2.GuildId == guildId
                                                                                                                   && obj2.UserId == obj.Key)
                                                                                                    .Select(obj2 => (DateTime?)obj2.TimeStamp)
                                                                                                    .FirstOrDefault()
                                                         })
                                          .OrderByDescending(obj => obj.Points)
                                          .ToList();

            var ranks = _repositoryFactory.GetRepository<GuildRankRepository>()
                                          .GetQuery()
                                          .Where(obj => obj.GuildId == guildId)
                                          .Select(obj => new GuildRankDistributionData
                                                         {
                                                             Id = obj.Id,
                                                             Order = obj.Order,
                                                             Percentage = obj.Percentage
                                                         })
                                          .OrderByDescending(obj => obj.Order)
                                          .ToList();

            AssignRanks(guildId, users, ranks, loginQuery, userConfigurations, inactivityLimit);
            AssignInactiveUsers(guildId, today, ranks, accountsQuery, loginQuery, userConfigurations, inactivityLimit);

            _repositoryFactory.GetRepository<GuildRankAssignmentRepository>()
                              .RemoveRange(obj => accountsQuery.Any(obj2 => obj2.UserId == obj.UserId
                                                                            && guildMemberQuery.Any(obj3 => obj3.Name == obj2.Name
                                                                                                            && obj3.GuildId == obj.GuildId
                                                                                                            && obj3.Date == today)) == false);
        }

        return Task.CompletedTask;
    }

    #endregion // LocatedAsyncJob
}