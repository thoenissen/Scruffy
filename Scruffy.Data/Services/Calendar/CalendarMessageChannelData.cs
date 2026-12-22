namespace Scruffy.Data.Services.Calendar;

/// <summary>
/// Channel of the calendar overview message
/// </summary>
public class CalendarMessageChannelData
{
    #region Properties

    /// <summary>
    /// Id of the channel
    /// </summary>
    public ulong ChannelId { get; set; }

    /// <summary>
    /// Id of the message
    /// </summary>
    public ulong? MessageId { get; set; }

    /// <summary>
    /// Additional data
    /// </summary>
    public string AdditionalData { get; set; }

    #endregion // Properties
}