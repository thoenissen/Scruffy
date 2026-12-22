namespace Scruffy.Data.Services.Guild;

/// <summary>
/// Points of a role
/// </summary>
public class GuildSpecialRankRolePointsData
{
    #region Properties

    /// <summary>
    /// Id of the discord role
    /// </summary>
    public ulong DiscordRoleId { get; set; }

    /// <summary>
    /// Points
    /// </summary>
    public double Points { get; set; }

    #endregion // Properties
}