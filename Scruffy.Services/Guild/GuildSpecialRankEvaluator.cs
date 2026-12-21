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
        var points = new List<double>();

        if (configuration.IgnoreRoles.Any(obj => roleIds.Any(obj2 => obj2 == obj)) == false)
        {
            foreach (var role in configuration.Roles)
            {
                if (roleIds.Any(obj => obj == role.DiscordRoleId))
                {
                    points.Add(role.Points);
                }
            }
        }

        return points;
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
        if (configuration.IgnoreRoles.Any(obj => roleIds.Any(obj2 => obj2 == obj)) == false)
        {
            var isRoleAssigned = roleIds.Any(obj => obj == configuration.DiscordRoleId);

            if (isRoleAssigned)
            {
                if (configuration.Users.Any(obj => obj.Id == userId) == false)
                {
                    return false;
                }
            }
            else if (configuration.Users.FirstOrDefault(obj => obj.Id == userId)?.IsGrantRole == true)
            {
                return true;
            }
        }

        return null;
    }

    #endregion // Methods
}