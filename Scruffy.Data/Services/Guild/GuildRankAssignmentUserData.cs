namespace Scruffy.Data.Services.Guild;

/// <summary>
/// User whose guild rank is determined
/// </summary>
public class GuildRankAssignmentUserData
{
    #region Properties

    /// <summary>
    /// Id of the user
    /// </summary>
    public long UserId { get; set; }

    /// <summary>
    /// Points
    /// </summary>
    public double Points { get; set; }

    /// <summary>
    /// Id of the current rank
    /// </summary>
    public int? CurrentRankId { get; set; }

    /// <summary>
    /// Timestamp of the current rank assignment
    /// </summary>
    public DateTime? CurrentRankAssignment { get; set; }

    #endregion // Properties
}