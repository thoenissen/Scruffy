namespace Scruffy.Data.Services.Calendar;

/// <summary>
/// Appointment which is shown in the calendar overview message
/// </summary>
public class CalendarMessageAppointmentData
{
    #region Properties

    /// <summary>
    /// Time stamp
    /// </summary>
    public DateTime TimeStamp { get; set; }

    /// <summary>
    /// Description
    /// </summary>
    public string Description { get; set; }

    /// <summary>
    /// Id of the discord event
    /// </summary>
    public ulong? DiscordEventId { get; set; }

    /// <summary>
    /// Discord id of the leader
    /// </summary>
    public ulong? LeaderId { get; set; }

    #endregion // Properties
}