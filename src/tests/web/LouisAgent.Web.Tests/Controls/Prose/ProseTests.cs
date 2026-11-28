using LouisAgent.Web.Controls.Code;
using LouisAgent.Web.Controls.Figures;
using LouisAgent.Web.Controls.Prose;
using LouisAgent.Web.Controls.Rows;

namespace LouisAgent.Web.Tests.Controls.Prose;

/// <summary>
/// The plain parts of running text: a sentence of words and links, a quoted answer, a block of code that wraps, a
/// line of a change by its sign, and a figure a page can find.
/// </summary>
public class ProseTests
{
    [Test]
    public void ASentence_HoldsItsWords_AsOneParagraph()
    {
        using var ctx = new BunitContext();

        var sentence = ctx.Render<Sentence>(p => p.Add(line => line.Part, "regrade-said")
            .AddChildContent("Graded again: <a href=\"x\">the run</a>."));

        Assert.That(sentence.Find("p[data-part=regrade-said]").TextContent, Is.EqualTo("Graded again: the run."));
    }

    [Test]
    public void AQuote_IsSetApart()
    {
        using var ctx = new BunitContext();

        var quote = ctx.Render<Quote>(p => p.Add(answer => answer.Text, "Rooms from R900."));

        Assert.That(quote.Find("blockquote.quote").TextContent, Is.EqualTo("Rooms from R900."));
    }

    [Test]
    public void CodeInABlock_IsText_NeverMarkup()
    {
        using var ctx = new BunitContext();

        var block = ctx.Render<CodeBlock>(p => p.Add(code => code.Text, "<b>{\"a\":1}</b>"));

        Assert.Multiple(() =>
        {
            Assert.That(block.Find("pre.code-block").TextContent, Is.EqualTo("<b>{\"a\":1}</b>"));
            Assert.That(block.FindAll("b"), Is.Empty);
        });
    }

    [Test]
    public void AChange_ShowsItsSign_WhatHappened_AndWhy()
    {
        using var ctx = new BunitContext();

        var row = ctx.Render<SignedRow>(p => p
            .Add(change => change.Sign, "+").Add(change => change.Text, "A criterion was added")
            .Add(change => change.Why, "Says the price").Add(change => change.Part, "regrade-change"));

        var root = row.Find("[data-part=regrade-change]");
        Assert.Multiple(() =>
        {
            Assert.That(root.QuerySelector(".signed-row-sign")!.TextContent, Is.EqualTo("+"));
            Assert.That(root.QuerySelector(".signed-row-text")!.TextContent, Is.EqualTo("A criterion was added"));
            Assert.That(root.QuerySelector(".signed-row-why")!.TextContent, Is.EqualTo("Says the price"));
        });
    }

    [Test]
    public void AFigure_CanNameItsPart()
    {
        using var ctx = new BunitContext();

        var figure = ctx.Render<Figure>(p => p
            .Add(one => one.Value, "R 1.20").Add(one => one.Name, "Agent cost").Add(one => one.Part, "run-cost"));

        Assert.That(figure.Find("[data-part=run-cost]").TextContent, Does.Contain("R 1.20"));
    }

    /// <summary>A part's summary is a sentence in the summary's look.</summary>
    [Test]
    public void ASummary_IsASentence_InTheSummarysLook()
    {
        using var ctx = new BunitContext();

        var summary = ctx.Render<Sentence>(p => p.Add(line => line.Summary, true).AddChildContent("What I build."));

        Assert.That(summary.Find("p").ClassList, Is.EquivalentTo(new[] { "sentence", "summary" }));
    }

    /// <summary>A piece of a line is named by its part, so a test or a script can find what it holds.</summary>
    [Test]
    public void APieceOfALine_IsNamedByItsPart()
    {
        using var ctx = new BunitContext();

        var piece = ctx.Render<TextPiece>(p => p.Add(one => one.Part, "cv-town").AddChildContent("<b>Paternoster</b>"));

        Assert.That(piece.Find("span[data-part=cv-town] > b").TextContent, Is.EqualTo("Paternoster"));
    }

    /// <summary>A group of a part's pieces is a block named by its part, so a test can find what it holds.</summary>
    [Test]
    public void AGroup_IsABlockNamedByItsPart()
    {
        using var ctx = new BunitContext();

        var group = ctx.Render<PartGroup>(p =>
            p.Add(one => one.Part, "cv-interests").AddChildContent("<p>Fishing</p>"));

        Assert.That(group.Find("div[data-part=cv-interests] > p").TextContent, Is.EqualTo("Fishing"));
    }
}
