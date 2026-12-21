namespace Scruffy.Data.Services.Raid;

/// <summary>
/// Appointment which is shown in the raid message
/// </summary>
public class RaidMessageAppointmentData
{
    #region Properties

    /// <summary>
    /// Time stamp of the appointment
    /// </summary>
    public DateTime TimeStamp { get; set; }

    /// <summary>
    /// Deadline of the registration
    /// </summary>
    public DateTime Deadline { get; set; }

    /// <summary>
    /// Id of the channel
    /// </summary>
    public ulong ChannelId { get; set; }

    /// <summary>
    /// Id of the message
    /// </summary>
    public ulong MessageId { get; set; }

    /// <summary>
    /// Alias name of the configuration
    /// </summary>
    public string AliasName { get; set; }

    /// <summary>
    /// Thumbnail
    /// </summary>
    public string Thumbnail { get; set; }

    /// <summary>
    /// Title
    /// </summary>
    public string Title { get; set; }

    /// <summary>
    /// Description
    /// </summary>
    public string Description { get; set; }

    /// <summary>
    /// Number of groups
    /// </summary>
    public int GroupCount { get; set; }

    /// <summary>
    /// Experience levels with slots
    /// </summary>
    public List<RaidMessageExperienceLevelData> ExperienceLevels { get; set; }

    /// <summary>
    /// Registrations
    /// </summary>
    public List<RaidMessageRegistrationData> Registrations { get; set; }

    #endregion // Properties
}