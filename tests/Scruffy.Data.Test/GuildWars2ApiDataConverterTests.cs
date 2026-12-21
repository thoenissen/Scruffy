using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Data.Converter;
using Scruffy.Data.Enumerations.GuildWars2;
using Scruffy.Data.Json.GuildWars2.Core;

namespace Scruffy.Data.Test;

/// <summary>
/// Tests for <see cref="GuildWars2ApiDataConverter"/>
/// </summary>
[TestClass]
public class GuildWars2ApiDataConverterTests
{
    #region Methods

    /// <summary>
    /// Several permissions are combined to one flags value
    /// </summary>
    [TestMethod]
    public void ToPermissionCombinesPermissions()
    {
        var permissions = GuildWars2ApiDataConverter.ToPermission([
                                                                      TokenInformation.Permission.Account,
                                                                      TokenInformation.Permission.Characters,
                                                                      TokenInformation.Permission.Progression
                                                                  ]);

        Assert.AreEqual(GuildWars2ApiPermission.RequiredPermissions, permissions);
    }

    /// <summary>
    /// Permissions Scruffy doesn't know are ignored
    /// </summary>
    [TestMethod]
    public void ToPermissionIgnoresUnknownPermissions()
    {
        var permissions = GuildWars2ApiDataConverter.ToPermission([TokenInformation.Permission.Wallet, "not-a-permission"]);

        Assert.AreEqual(GuildWars2ApiPermission.Wallet, permissions);
    }

    /// <summary>
    /// Missing permissions are treated as no permissions
    /// </summary>
    [TestMethod]
    public void ToPermissionReturnsNoneForNull()
    {
        Assert.AreEqual(GuildWars2ApiPermission.None, GuildWars2ApiDataConverter.ToPermission(null));
    }

    /// <summary>
    /// Item types are mapped by name, everything else is unknown
    /// </summary>
    /// <param name="typeString">Type name of the API</param>
    /// <param name="expected">Expected item type</param>
    [TestMethod]
    [DataRow("Weapon", GuildWars2ItemType.Weapon)]
    [DataRow("MiniPet", GuildWars2ItemType.MiniPet)]
    [DataRow("weapon", GuildWars2ItemType.Unknown)]
    [DataRow(null, GuildWars2ItemType.Unknown)]
    public void ToItemTypeMapsName(string typeString, GuildWars2ItemType expected)
    {
        Assert.AreEqual(expected, GuildWars2ApiDataConverter.ToItemType(typeString));
    }

    #endregion // Methods
}