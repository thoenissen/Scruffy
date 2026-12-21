using Scruffy.Data.Entity.Tables.Guild;
using Scruffy.Data.Services.Guild;

namespace Scruffy.Services.Guild;

/// <summary>
/// Compares the current ranks of the members with the ranks they should have
/// </summary>
public static class GuildRankEvaluator
{
    #region Methods

    /// <summary>
    /// Check whether a role belongs to a rank which the member doesn't have
    /// </summary>
    /// <param name="roleId">Id of the role</param>
    /// <param name="assignedRoleId">Id of the role of the current rank or <see langword="null"/> if the member has no rank</param>
    /// <param name="rankRoles">Ids of the roles of all ranks</param>
    /// <returns>Has the role to be removed?</returns>
    public static bool IsObsoleteRole(ulong roleId, ulong? assignedRoleId, List<ulong> rankRoles)
    {
        return assignedRoleId != roleId
               && rankRoles.Contains(roleId);
    }

    /// <summary>
    /// Get the ranks which have to be changed in game
    /// </summary>
    /// <param name="currentRanks">Names of the current ranks by account name</param>
    /// <param name="assignedRanks">Assigned ranks by account name</param>
    /// <param name="ranks">All ranks of the guild</param>
    /// <returns>Required ranks and the affected accounts</returns>
    public static List<(string Rank, string Name, int Order)> GetRequiredChanges(Dictionary<string, string> currentRanks, Dictionary<string, GuildRankEntity> assignedRanks, IQueryable<GuildRankOrderData> ranks)
    {
        var requiredChanges = new List<(string Rank, string Name, int Order)>();

        foreach (var (name, currentRank) in currentRanks)
        {
            var requiredRank = assignedRanks.TryGetValue(name, out var assignedRank)
                                   ? GetAssignedRank(currentRank, assignedRank, ranks)
                                   : GetRankWithoutAssignment(currentRank, ranks);

            if (requiredRank != null)
            {
                requiredChanges.Add((requiredRank.InGameName, name, requiredRank.Order));
            }
        }

        return requiredChanges;
    }

    /// <summary>
    /// Get the required rank of a member with an assigned rank
    /// </summary>
    /// <param name="currentRank">Name of the current rank</param>
    /// <param name="assignedRank">Assigned rank</param>
    /// <param name="ranks">All ranks of the guild</param>
    /// <returns>Required rank or <see langword="null"/> if the member already has it</returns>
    private static GuildRankOrderData GetAssignedRank(string currentRank, GuildRankEntity assignedRank, IQueryable<GuildRankOrderData> ranks)
    {
        return currentRank != assignedRank.InGameName
                   ? ranks.First(obj => obj.InGameName == assignedRank.InGameName)
                   : null;
    }

    /// <summary>
    /// Get the required rank of a member without an assigned rank, which is the one with the highest order
    /// </summary>
    /// <param name="currentRank">Name of the current rank</param>
    /// <param name="ranks">All ranks of the guild</param>
    /// <returns>Required rank or <see langword="null"/> if the member already has it</returns>
    private static GuildRankOrderData GetRankWithoutAssignment(string currentRank, IQueryable<GuildRankOrderData> ranks)
    {
        var rank = ranks.OrderByDescending(obj => obj.Order)
                        .First();

        return currentRank != rank.InGameName
                   ? rank
                   : null;
    }

    #endregion // Methods
}