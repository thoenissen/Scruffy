using System;
using System.Linq;

using Discord;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Services.GuildWars2;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="LogEmbedPaginator"/>
/// </summary>
[TestClass]
public class LogEmbedPaginatorTests
{
    #region Fields

    /// <summary>
    /// Paginator
    /// </summary>
    private readonly LogEmbedPaginator _paginator = new(() => new EmbedBuilder().WithTitle("Title"));

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Lines are collected in one field until it is completed
    /// </summary>
    [TestMethod]
    public void LinesAreCollectedInOneField()
    {
        Assert.IsFalse(_paginator.AddLine("Field", "First"));
        Assert.IsFalse(_paginator.AddLine("Field", "Second"));

        _paginator.CompleteField("Field");

        var field = _paginator.Embeds.Single().Fields.Single();

        Assert.AreEqual("Field", field.Name);
        Assert.AreEqual($"First{Environment.NewLine}Second", field.Value.ToString()?.TrimEnd());
    }

    /// <summary>
    /// A new field is started as soon as the length would reach 1024 characters without the last line break
    /// </summary>
    /// <param name="secondLineLength">Length of the second line</param>
    /// <param name="expectedFields">Expected count of fields</param>
    [TestMethod]
    [DataRow(23, 1)]
    [DataRow(24, 2)]
    public void FieldIsCompletedBeforeLimit(int secondLineLength, int expectedFields)
    {
        var firstLine = new string('a', 1000 - Environment.NewLine.Length);

        _paginator.AddLine("Field", firstLine);

        Assert.AreEqual(expectedFields == 2, _paginator.AddLine("Field", new string('b', secondLineLength)));

        _paginator.CompleteField("Field");

        Assert.HasCount(expectedFields, _paginator.Embeds.Single().Fields);
    }

    /// <summary>
    /// A new embed with the same title is started when a field does not fit anymore
    /// </summary>
    [TestMethod]
    public void EmbedIsCompletedBeforeLimit()
    {
        for (var index = 0; index < 6; index++)
        {
            _paginator.AddLine("Field", new string('a', 1000));
            _paginator.CompleteField("Field");
        }

        Assert.HasCount(2, _paginator.Embeds);
        Assert.HasCount(5, _paginator.Embeds[0].Fields);
        Assert.HasCount(1, _paginator.Embeds[1].Fields);
        Assert.AreEqual("Title", _paginator.Embeds[1].Title);
    }

    #endregion // Methods
}