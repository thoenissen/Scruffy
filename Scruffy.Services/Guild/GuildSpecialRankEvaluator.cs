using Scruffy.Data.Services.Guild;

namespace Scruffy.Services.Guild;

/// <summary>
/// Evaluates the configuration of special ranks for a user
/// </summary>
public static class GuildSpecialRankEvaluator
{
    #region Methods

    /// <summary>
    /// Get the points which a user receives for the assigned roles
    /// </summary>
    /// <param name="configuration">Configuration</param>
    /// <param name="roleIds">Ids of the roles of the user</param>
    /// <returns>Points of each matching role</returns>
    public static List<double> GetRolePoints(GuildSpecialRankPointsConfigurationData configuration, IReadOnlyCollection<ulong> roleIds)
    {
        if (IsIgnored(configuration.IgnoreRoles, roleIds))
        {
            return [];
        }

        return configuration.Roles
                            .Where(obj => roleIds.Contains(obj.DiscordRoleId))
                            .Select(obj => obj.Points)
                            .ToList();
    }

    /// <summary>
    /// Check whether the role of a special rank has to be granted or revoked
    /// </summary>
    /// <param name="configuration">Configuration</param>
    /// <param name="userId">Discord id of the user</param>
    /// <param name="roleIds">Ids of the roles of the user</param>
    /// <returns><see langword="true"/> to grant the role, <see langword="false"/> to revoke it and <see langword="null"/> if there is nothing to do</returns>
    public static bool? IsRoleToBeGranted(GuildSpecialRankRoleConfigurationData configuration, ulong userId, IReadOnlyCollection<ulong> roleIds)
    {
        if (IsIgnored(configuration.IgnoreRoles, roleIds))
        {
            return null;
        }

        var user = configuration.Users.FirstOrDefault(obj => obj.Id == userId);

        if (roleIds.Contains(configuration.DiscordRoleId))
        {
            return user == null ? false : null;
        }

        return user?.IsGrantRole == true ? true : null;
    }

    /// <summary>
    /// Check whether a user is excluded by a role
    /// </summary>
    /// <param name="ignoreRoles">Ids of the roles which exclude a user</param>
    /// <param name="roleIds">Ids of the roles of the user</param>
    /// <returns>Is the user excluded?</returns>
    private static bool IsIgnored(IEnumerable<ulong> ignoreRoles, IReadOnlyCollection<ulong> roleIds)
    {
        return ignoreRoles.Any(obj => roleIds.Contains(obj));
    }

    #endregion // Methods
}