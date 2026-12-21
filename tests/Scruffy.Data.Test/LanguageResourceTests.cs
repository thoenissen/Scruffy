using System.IO;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Newtonsoft.Json;

using Scruffy.Data.Converter;
using Scruffy.Data.Services.Core;

namespace Scruffy.Data.Test;

/// <summary>
/// Tests for the embedded language resources
/// </summary>
[TestClass]
public class LanguageResourceTests
{
    #region Methods

    /// <summary>
    /// The German texts are embedded and can be read
    /// </summary>
    [TestMethod]
    public void GermanTextsCanBeLoaded()
    {
        using (var stream = typeof(GuildWars2ApiDataConverter).Assembly.GetManifestResourceStream("Scruffy.Data.Resources.Languages.de-DE.json"))
        {
            Assert.IsNotNull(stream);

            using (var reader = new StreamReader(stream))
            {
                var data = JsonConvert.DeserializeObject<LocalizationData>(reader.ReadToEnd());

                Assert.AreEqual("de-DE", data.CultureInfo);
                Assert.IsNotEmpty(data.TranslationGroups);
            }
        }
    }

    #endregion // Methods
}