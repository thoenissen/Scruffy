using Scruffy.Data.Entity.Tables.Raid;

namespace Scruffy.Data.Services.Raid;

/// <summary>
/// Appointment registration data
/// </summary>
public class RaidAppointmentRegistrationData
{
    #region Properties

    /// <summary>
    /// Id of the Discord account
    /// </summary>
    public ulong DiscordAccountId { get; set; }

    /// <summary>
    /// Current raid points
    /// </summary>
    public double Points { get; set; }

    /// <summary>
    /// Id of the experience level at which the user is lined up
    /// </summary>
    public long? LineupExperienceLevelId { get; set; }

    /// <summary>
    /// Id of the experience level of the user
    /// </summary>
    public int? ExperienceLevelId { get; set; }

    /// <summary>
    /// Emoji of the experience level of the user
    /// </summary>
    public ulong? ExperienceLevelDiscordEmote { get; set; }

    /// <summary>
    /// Registered roles
    /// </summary>
    public List<RaidRoleEntity> Roles { get; set; }

    /// <summary>
    /// Timestamp of the registration
    /// </summary>
    public DateTime RegistrationTimeStamp { get; set; }

    #endregion // Properties
}