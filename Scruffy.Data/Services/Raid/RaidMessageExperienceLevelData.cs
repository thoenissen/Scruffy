namespace Scruffy.Data.Services.Raid;

/// <summary>
/// Experience level with slots which is shown in the raid message
/// </summary>
public class RaidMessageExperienceLevelData
{
    #region Properties

    /// <summary>
    /// Id of the experience level
    /// </summary>
    public long RaidExperienceLevelId { get; set; }

    /// <summary>
    /// Discord emoji
    /// </summary>
    public ulong DiscordEmoji { get; set; }

    /// <summary>
    /// Description
    /// </summary>
    public string Description { get; set; }

    /// <summary>
    /// Rank
    /// </summary>
    public int Rank { get; set; }

    /// <summary>
    /// Number of slots per group
    /// </summary>
    public long Count { get; set; }

    #endregion // Properties
}