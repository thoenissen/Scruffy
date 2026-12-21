using Scruffy.Data.Entity.Tables.Raid;

namespace Scruffy.Data.Services.Raid;

/// <summary>
/// Registration which is shown in the raid message
/// </summary>
public class RaidMessageRegistrationData
{
    #region Properties

    /// <summary>
    /// Discord id of the user
    /// </summary>
    public ulong UserId { get; set; }

    /// <summary>
    /// Current raid points
    /// </summary>
    public double Points { get; set; }

    /// <summary>
    /// Id of the experience level the user is lined up for
    /// </summary>
    public long? LineupExperienceLevelId { get; set; }

    /// <summary>
    /// Id of the experience level of the user
    /// </summary>
    public int? ExperienceLevelId { get; set; }

    /// <summary>
    /// Discord emoji of the experience level of the user
    /// </summary>
    public ulong? ExperienceLevelDiscordEmote { get; set; }

    /// <summary>
    /// Roles
    /// </summary>
    public List<RaidRoleEntity> Roles { get; set; }

    /// <summary>
    /// Time stamp of the registration
    /// </summary>
    public DateTime RegistrationTimeStamp { get; set; }

    #endregion // Properties
}