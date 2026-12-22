namespace Scruffy.Data.Services.Guild;

/// <summary>
/// User who has enough points to keep the role of a special rank
/// </summary>
public class GuildSpecialRankUserData
{
    #region Properties

    /// <summary>
    /// Id of the discord account
    /// </summary>
    public ulong Id { get; set; }

    /// <summary>
    /// Does the user have enough points to be granted the role?
    /// </summary>
    public bool IsGrantRole { get; set; }

    #endregion // Properties
}