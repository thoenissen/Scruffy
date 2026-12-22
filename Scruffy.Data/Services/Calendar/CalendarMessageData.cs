namespace Scruffy.Data.Services.Calendar;

/// <summary>
/// Calendar which is shown in the overview message
/// </summary>
public class CalendarMessageData
{
    #region Properties

    /// <summary>
    /// Id of the discord server
    /// </summary>
    public ulong DiscordServerId { get; set; }

    /// <summary>
    /// Channel of the message
    /// </summary>
    public CalendarMessageChannelData Channel { get; set; }

    /// <summary>
    /// Appointments
    /// </summary>
    public List<CalendarMessageAppointmentData> Appointments { get; set; }

    /// <summary>
    /// Templates with a link
    /// </summary>
    public List<CalendarMessageTemplateData> Templates { get; set; }

    #endregion // Properties
}