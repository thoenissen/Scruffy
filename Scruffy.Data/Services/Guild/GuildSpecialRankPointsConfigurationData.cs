namespace Scruffy.Data.Services.Guild;

/// <summary>
/// Configuration of the points of a special rank
/// </summary>
public class GuildSpecialRankPointsConfigurationData
{
    #region Properties

    /// <summary>
    /// Id
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// Id of the discord server
    /// </summary>
    public ulong DiscordServerId { get; set; }

    /// <summary>
    /// Maximum number of points
    /// </summary>
    public double MaximumPoints { get; set; }

    /// <summary>
    /// Roles which grant points
    /// </summary>
    public IEnumerable<GuildSpecialRankRolePointsData> Roles { get; set; }

    /// <summary>
    /// Roles which exclude a user
    /// </summary>
    public IEnumerable<ulong> IgnoreRoles { get; set; }

    #endregion // Properties
}