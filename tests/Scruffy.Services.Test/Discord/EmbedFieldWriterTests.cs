using System.Linq;

using Discord;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.Discord;

namespace Scruffy.Services.Test.Discord;

/// <summary>
/// Tests for <see cref="EmbedFieldWriter"/>
/// </summary>
[TestClass]
public class EmbedFieldWriterTests
{
    #region Methods

    /// <summary>
    /// Without lines, a single field without a number is added
    /// </summary>
    [TestMethod]
    public void CompleteAddsFieldWithoutLines()
    {
        var builder = new EmbedBuilder();

        new EmbedFieldWriter(builder, "Title").Complete();

        Assert.HasCount(1, builder.Fields);
        Assert.AreEqual("Title", builder.Fields[0].Name);
        Assert.AreEqual("\u200B", builder.Fields[0].Value);
    }

    /// <summary>
    /// A line which doesn't fit into the current field starts the next one and all fields are numbered
    /// </summary>
    [TestMethod]
    public void AppendStartsNextFieldAtMaximumLength()
    {
        var builder = new EmbedBuilder();
        var writer = new EmbedFieldWriter(builder, "Title");

        writer.Append(new string('a', 1000));
        writer.Append(new string('b', 24));
        writer.Append("c");
        writer.Complete();

        Assert.AreSequenceEqual(["Title #1", "Title #2"], builder.Fields.Select(obj => obj.Name));
        Assert.AreEqual(new string('a', 1000) + new string('b', 24), builder.Fields[0].Value);
        Assert.AreEqual("c\u200B", builder.Fields[1].Value);
    }

    #endregion // Methods
}