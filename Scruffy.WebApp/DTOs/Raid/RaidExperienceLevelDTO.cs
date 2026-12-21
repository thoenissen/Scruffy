namespace Scruffy.WebApp.DTOs.Raid;

/// <summary>
/// Experience level data for the raid commit page
/// </summary>
public record RaidExperienceLevelDTO
{
    #region Properties

    /// <summary>
    /// Experience level ID
    /// </summary>
    public long Id { get; init; }

    /// <summary>
    /// Description
    /// </summary>
    public string Description { get; init; }

    /// <summary>
    /// Rank
    /// </summary>
    public int Rank { get; init; }

    /// <summary>
    /// Participation points
    /// </summary>
    public double ParticipationPoints { get; init; }

    #endregion // Properties
}