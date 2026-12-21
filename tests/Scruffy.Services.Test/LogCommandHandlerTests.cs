using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.GuildWars2;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="LogCommandHandler"/>
/// </summary>
[TestClass]
public class LogCommandHandlerTests
{
    #region Methods

    /// <summary>
    /// The sub title of a player group is indented with special Unicode spaces
    /// </summary>
    /// <param name="isIndented">Whether the sub title is indented by an additional level</param>
    /// <param name="expected">Expected sub title</param>
    [TestMethod]
    [DataRow(false, "\u2005\u2514 Group 1")]
    [DataRow(true, "\u2002\u2005\u2514 Group 1")]
    public void PlayerGroupTitleIsIndentedWithUnicodeSpaces(bool isIndented, string expected)
    {
        Assert.AreEqual(expected, LogCommandHandler.BuildPlayerGroupTitle("Group 1", isIndented));
    }

    #endregion // Methods
}