using Scruffy.Data.Enumerations.GuildWars2;

namespace Scruffy.Services.Account;

/// <summary>
/// Problems found while validating the accounts
/// </summary>
internal sealed class AccountValidationResult
{
    #region Properties

    /// <summary>
    /// Accounts which are invalid or have missing permissions
    /// </summary>
    public List<(string Name, GuildWars2ApiPermission Permissions)> InvalidPermissions { get; } = [];

    /// <summary>
    /// Renamed accounts
    /// </summary>
    public List<(string Name, string NewName)> InvalidNames { get; } = [];

    /// <summary>
    /// Accounts which could not be checked
    /// </summary>
    public List<(string Name, string Exception)> UnknownErrors { get; } = [];

    /// <summary>
    /// Was any problem found?
    /// </summary>
    public bool HasProblems => InvalidPermissions.Count > 0
                               || InvalidNames.Count > 0
                               || UnknownErrors.Count > 0;

    #endregion // Properties
}