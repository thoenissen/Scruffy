namespace Scruffy.Data.Services.Guild;

/// <summary>
/// Share of a rank in the distribution of the guild members
/// </summary>
public class GuildRankDistributionData
{
    #region Properties

    /// <summary>
    /// Id
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Order
    /// </summary>
    public int Order { get; set; }

    /// <summary>
    /// Percentage of the guild members
    /// </summary>
    public double Percentage { get; set; }

    #endregion // Properties
}