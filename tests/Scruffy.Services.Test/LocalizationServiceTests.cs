using System.IO;
using System.Text;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.Core.Localization;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="LocalizationService"/> and <see cref="LocalizationGroup"/>
/// </summary>
[TestClass]
public class LocalizationServiceTests
{
    #region Fields

    /// <summary>
    /// Language data with a single group
    /// </summary>
    private const string LanguageData = """
                                        {
                                          "CultureInfo": "de-DE",
                                          "Description": "Deutsch",
                                          "TranslationGroups": {
                                            "Group": {
                                              "Greeting": "Hallo",
                                              "Points": "{0:0.0} Punkte"
                                            }
                                          }
                                        }
                                        """;

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Known keys return the translated text
    /// </summary>
    [TestMethod]
    public void GetTextReturnsTranslation()
    {
        var group = CreateService().GetGroup("Group");

        Assert.AreEqual("Hallo", group.GetText("Greeting", "Hello"));
    }

    /// <summary>
    /// Unknown keys return the fallback
    /// </summary>
    [TestMethod]
    public void GetTextReturnsFallbackForUnknownKey()
    {
        var group = CreateService().GetGroup("Group");

        Assert.AreEqual("Bye", group.GetText("Farewell", "Bye"));
    }

    /// <summary>
    /// Unknown groups are empty and return the fallback
    /// </summary>
    [TestMethod]
    public void GetGroupReturnsEmptyGroupForUnknownKey()
    {
        var group = CreateService().GetGroup("Unknown");

        Assert.AreEqual("Hello", group.GetText("Greeting", "Hello"));
    }

    /// <summary>
    /// Arguments are formatted with the culture of the language, not the culture of the machine
    /// </summary>
    [TestMethod]
    public void GetFormattedTextUsesCultureOfLanguage()
    {
        var group = CreateService().GetGroup("Group");

        Assert.AreEqual("1,5 Punkte", group.GetFormattedText("Points", "{0} points", 1.5));
    }

    /// <summary>
    /// Creates a service with loaded language data
    /// </summary>
    /// <returns>The created service</returns>
    private static LocalizationService CreateService()
    {
        var service = new LocalizationService();

        using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(LanguageData)))
        {
            service.Load(stream);
        }

        return service;
    }

    #endregion // Methods
}