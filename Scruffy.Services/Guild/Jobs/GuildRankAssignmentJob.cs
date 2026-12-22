using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Guild;
using Scruffy.Data.Entity.Repositories.GuildWars2.Account;
using Scruffy.Data.Entity.Repositories.GuildWars2.Guild;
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
    /// Get the ids of the ranks, beginning with the highest order
    /// </summary>
    /// <param name="ranks">Ranks</param>
    /// <returns>Ids of the ranks</returns>
    private static IEnumerable<int> GetRankIdsByOrder(List<GuildRankDistributionData> ranks)
    {
        return ranks.OrderByDescending(obj => obj.Order)
                    .Select(obj => obj.Id);
    }

    /// <summary>
    /// Check whether the rank of a user has to be changed. A rank is kept for at least seven days.
    /// </summary>
    /// <param name="user">User</param>
    /// <param name="earnedRank">Rank which the user has earned</param>
    /// <returns>Has the rank to be changed?</returns>
    private static bool IsRankChangeDue(GuildRankAssignmentUserData user, GuildRankAssignmentData earnedRank)
    {
        return user.CurrentRankId != earnedRank.RankId
               && (user.CurrentRankAssignment == null
                   || DateTime.Now - user.CurrentRankAssignment > TimeSpan.FromDays(7));
    }

    /// <summary>
    /// Get all members without a fixed rank and their points
    /// </summary>
    /// <param name="guildId">Id of the guild</param>
    /// <param name="limit">Date of the first points which are considered</param>
    /// <param name="today">Current date</param>
    /// <returns>Users in descending order of their points</returns>
    private List<GuildRankAssignmentUserData> GetUsers(long guildId, DateTime limit, DateTime today)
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

        return _repositoryFactory.GetRepository<GuildRankCurrentPointsRepository>()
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
    }

    /// <summary>
    /// Get the ranks of a guild
    /// </summary>
    /// <param name="guildId">Id of the guild</param>
    /// <returns>Ranks, beginning with the highest order</returns>
    private List<GuildRankDistributionData> GetRanks(long guildId)
    {
        return _repositoryFactory.GetRepository<GuildRankRepository>()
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
    }

    /// <summary>
    /// Assign the ranks which the members have earned
    /// </summary>
    /// <param name="guildId">Id of the guild</param>
    /// <param name="users">Users in descending order of their points</param>
    /// <param name="ranks">Ranks, beginning with the highest order</param>
    /// <param name="inactivityLimit">Users without a login since this date are inactive</param>
    private void AssignRanks(long guildId, List<GuildRankAssignmentUserData> users, List<GuildRankDistributionData> ranks, DateTime inactivityLimit)
    {
        var distribution = new GuildRankDistribution(ranks, users.Count);
        var inactiveRankId = GetRankIdsByOrder(ranks).FirstOrDefault();

        foreach (var user in users)
        {
            var earnedRank = distribution.TakeSlot();

            if (IsRankChangeDue(user, earnedRank) == false)
            {
                continue;
            }

            if (_repositoryFactory.GetRepository<GuildRankAssignmentRepository>()
                                  .AddOrRefresh(obj => obj.UserId == user.UserId
                                                       && obj.GuildId == guildId,
                                                obj =>
                                                {
                                                    obj.GuildId = guildId;
                                                    obj.UserId = user.UserId;

                                                    if (obj.RankId != inactiveRankId
                                                        || IsPromotionAllowed(guildId, user.UserId, inactivityLimit))
                                                    {
                                                        obj.RankId = distribution.GetNextRankId(user.CurrentRankId, earnedRank);
                                                        obj.TimeStamp = DateTime.Now;
                                                    }
                                                }) == false)
            {
                LoggingService.AddServiceLogEntry(Data.Enumerations.General.LogEntryLevel.Error, nameof(GuildRankAssignmentJob), "Assignment failed", null, _repositoryFactory.LastError);
            }
        }
    }

    /// <summary>
    /// Check whether a user with the rank for inactive users may be promoted
    /// </summary>
    /// <param name="guildId">Id of the guild</param>
    /// <param name="userId">Id of the user</param>
    /// <param name="inactivityLimit">Users without a login since this date are inactive</param>
    /// <returns>May the user be promoted?</returns>
    private bool IsPromotionAllowed(long guildId, long userId, DateTime inactivityLimit)
    {
        var loginQuery = _repositoryFactory.GetRepository<GuildWarsAccountDailyLoginCheckRepository>()
                                           .GetQuery()
                                           .Select(obj => obj);

        var userConfigurations = _repositoryFactory.GetRepository<GuildUserConfigurationRepository>()
                                                   .GetQuery()
                                                   .Select(obj => obj);

        return loginQuery.Any(obj => obj.Account.UserId == userId
                                     && obj.Date > inactivityLimit)
               || userConfigurations.Any(obj => obj.UserId == userId
                                                && obj.GuildId == guildId
                                                && obj.IsInactive);
    }

    /// <summary>
    /// Get all members with the given rank who have become inactive
    /// </summary>
    /// <param name="guildId">Id of the guild</param>
    /// <param name="lastRankId">Id of the rank</param>
    /// <param name="today">Current date</param>
    /// <param name="inactivityLimit">Users without a login since this date are inactive</param>
    /// <returns>Ids of the users</returns>
    private List<long> GetInactiveUsers(long guildId, int lastRankId, DateTime today, DateTime inactivityLimit)
    {
        var userConfigurations = _repositoryFactory.GetRepository<GuildUserConfigurationRepository>()
                                                   .GetQuery()
                                                   .Select(obj => obj);

        var accountsQuery = _repositoryFactory.GetRepository<GuildWarsAccountRepository>()
                                              .GetQuery()
                                              .Select(obj => obj);

        var loginQuery = _repositoryFactory.GetRepository<GuildWarsAccountDailyLoginCheckRepository>()
                                           .GetQuery()
                                           .Select(obj => obj);

        var rankAssignmentQuery = _repositoryFactory.GetRepository<GuildRankAssignmentRepository>()
                                                    .GetQuery()
                                                    .Select(obj => obj);

        var assignmentLimit = DateTime.Now.AddDays(-7);

        return _repositoryFactory.GetRepository<GuildWarsGuildHistoricMemberRepository>()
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
                                 .ToList();
    }

    /// <summary>
    /// Assign the rank for inactive users
    /// </summary>
    /// <param name="guildId">Id of the guild</param>
    /// <param name="ranks">Ranks, beginning with the highest order</param>
    /// <param name="today">Current date</param>
    /// <param name="inactivityLimit">Users without a login since this date are inactive</param>
    private void AssignInactiveUsers(long guildId, List<GuildRankDistributionData> ranks, DateTime today, DateTime inactivityLimit)
    {
        var inactiveRankId = GetRankIdsByOrder(ranks).FirstOrDefault();
        var lastRankId = GetRankIdsByOrder(ranks).Skip(1)
                                                 .FirstOrDefault();

        foreach (var userId in GetInactiveUsers(guildId, lastRankId, today, inactivityLimit))
        {
            _repositoryFactory.GetRepository<GuildRankAssignmentRepository>()
                              .AddOrRefresh(obj => obj.UserId == userId
                                                   && obj.GuildId == guildId,
                                            obj =>
                                            {
                                                obj.GuildId = guildId;
                                                obj.UserId = userId;
                                                obj.RankId = inactiveRankId;
                                                obj.TimeStamp = DateTime.Now;
                                            });
        }
    }

    /// <summary>
    /// Remove the ranks of all users who are no longer members
    /// </summary>
    /// <param name="today">Current date</param>
    private void RemoveFormerMembers(DateTime today)
    {
        var guildMemberQuery = _repositoryFactory.GetRepository<GuildWarsGuildHistoricMemberRepository>()
                                                 .GetQuery()
                                                 .Select(obj => obj);

        var accountsQuery = _repositoryFactory.GetRepository<GuildWarsAccountRepository>()
                                              .GetQuery()
                                              .Select(obj => obj);

        _repositoryFactory.GetRepository<GuildRankAssignmentRepository>()
                          .RemoveRange(obj => accountsQuery.Any(obj2 => obj2.UserId == obj.UserId
                                                                        && guildMemberQuery.Any(obj3 => obj3.Name == obj2.Name
                                                                                                        && obj3.GuildId == obj.GuildId
                                                                                                        && obj3.Date == today)) == false);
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
            var inactivityLimit = DateTime.Today.AddMonths(-1);
            var users = GetUsers(guildId, limit, today);
            var ranks = GetRanks(guildId);

            AssignRanks(guildId, users, ranks, inactivityLimit);
            AssignInactiveUsers(guildId, ranks, today, inactivityLimit);
            RemoveFormerMembers(today);
        }

        return Task.CompletedTask;
    }

    #endregion // LocatedAsyncJob
}