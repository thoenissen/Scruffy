namespace Scruffy.Data.Services.Guild;

/// <summary>
/// Configuration of the role of a special rank
/// </summary>
public class GuildSpecialRankRoleConfigurationData
{
    #region Properties

    /// <summary>
    /// Id
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// Description
    /// </summary>
    public string Description { get; set; }

    /// <summary>
    /// Id of the discord server
    /// </summary>
    public ulong DiscordServerId { get; set; }

    /// <summary>
    /// Id of the discord role
    /// </summary>
    public ulong DiscordRoleId { get; set; }

    /// <summary>
    /// Id of the channel for notifications
    /// </summary>
    public ulong? ChannelId { get; set; }

    /// <summary>
    /// Users who have enough points to keep the role
    /// </summary>
    public IEnumerable<GuildSpecialRankUserData> Users { get; set; }

    /// <summary>
    /// Roles which exclude a user
    /// </summary>
    public IEnumerable<ulong> IgnoreRoles { get; set; }

    #endregion // Properties
}