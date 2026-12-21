namespace Scruffy.Data.Services.LookingForGroup;

/// <summary>
/// Appointment which is shown in the looking for group message
/// </summary>
public class LookingForGroupMessageData
{
    #region Properties

    /// <summary>
    /// Id of the channel
    /// </summary>
    public ulong ChannelId { get; set; }

    /// <summary>
    /// Id of the message
    /// </summary>
    public ulong MessageId { get; set; }

    /// <summary>
    /// Title
    /// </summary>
    public string Title { get; set; }

    /// <summary>
    /// Description
    /// </summary>
    public string Description { get; set; }

    /// <summary>
    /// Id of the thread
    /// </summary>
    public ulong? ThreadId { get; set; }

    /// <summary>
    /// Date
    /// </summary>
    public DateTime? Date { get; set; }

    /// <summary>
    /// Maximum number of participants
    /// </summary>
    public int? ParticipantCount { get; set; }

    /// <summary>
    /// Participants
    /// </summary>
    public List<LookingForGroupMessageParticipantData> Participants { get; set; }

    #endregion // Properties
}