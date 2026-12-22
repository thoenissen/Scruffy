namespace Scruffy.Data.Services.LookingForGroup;

/// <summary>
/// Participant who is shown in the looking for group message
/// </summary>
public class LookingForGroupMessageParticipantData
{
    #region Properties

    /// <summary>
    /// Time stamp of the registration
    /// </summary>
    public DateTime RegistrationTimeStamp { get; set; }

    /// <summary>
    /// Discord id of the user
    /// </summary>
    public ulong UserId { get; set; }

    #endregion // Properties
}