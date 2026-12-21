namespace Scruffy.Data.Services.Calendar;

/// <summary>
/// Appointment template with a link which is shown in the calendar overview message
/// </summary>
public class CalendarMessageTemplateData
{
    #region Properties

    /// <summary>
    /// Description
    /// </summary>
    public string Description { get; set; }

    /// <summary>
    /// Link
    /// </summary>
    public string Uri { get; set; }

    #endregion // Properties
}