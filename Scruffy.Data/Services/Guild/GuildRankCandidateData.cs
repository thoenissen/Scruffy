namespace Scruffy.Data.Services.Guild;

/// <summary>
/// User whose guild rank is checked
/// </summary>
public class GuildRankCandidateData
{
    #region Properties

    /// <summary>
    /// User id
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
    /// Time stamp of the current rank assignment
    /// </summary>
    public DateTime? CurrentRankAssignment { get; set; }

    #endregion // Properties
}