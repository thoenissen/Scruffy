namespace Scruffy.Data.Services.Guild;

/// <summary>
/// Share of the guild members which a rank is intended for
/// </summary>
public class GuildRankQuotaData
{
    #region Properties

    /// <summary>
    /// Id of the rank
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Order of the rank
    /// </summary>
    public int Order { get; set; }

    /// <summary>
    /// Share of the members
    /// </summary>
    public double Percentage { get; set; }

    #endregion // Properties
}