using LouisAgent.Web.Controls.Lists;
using LouisAgent.Web.Controls.Text;
using LouisAgent.Web.Testing.Styles.Sheets;

namespace LouisAgent.Web.Tests.Controls.Text;

/// <summary>
/// The first two controls a site configures instead of writing HTML (ADR 0125, Louis: "all of H3 and p in a control
/// and all of ul and kids in a control"): a heading with its summary, and a list of named entries.
/// </summary>
public class TextControlsTests
{
    /// <summary>An intro is its heading and its summary, and code in the summary is code.</summary>
    [Test]
    public void AnIntro_IsItsHeadingAndItsLede()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<Intro>(parameters => parameters
            .Add(intro => intro.Title, "Core, and what sits on it.")
            .Add(intro => intro.Summary, "The engine holds the loop, in `LouisAgent.Core`."));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h3").TextContent, Is.EqualTo("Core, and what sits on it."));
            Assert.That(cut.Find("p.summary").TextContent, Is.EqualTo("The engine holds the loop, in LouisAgent.Core."));
            Assert.That(cut.Find("p.summary code").TextContent, Is.EqualTo("LouisAgent.Core"));
        });
    }

    /// <summary>A quiet line can set one part in bold, such as an email, where its words have a hole.</summary>
    [Test]
    public void AQuietLinesBoldPart_StandsInItsHole()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<QuietLine>(parameters => parameters
            .Add(line => line.Text, "You signed in as {0}. Give them this email.")
            .Add(line => line.Bold, "sam@x.test"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("span.muted").TextContent,
                Is.EqualTo("You signed in as sam@x.test. Give them this email."));
            Assert.That(cut.Find("strong").TextContent, Is.EqualTo("sam@x.test"));
            Assert.That(cut.Find("strong").ClassList, Is.EquivalentTo(new[] { "text-break" }));
        });
    }

    /// <summary>
    /// The bold part wears the theme's words' colour, which Bootstrap's own class for it wouldn't give in dark.
    /// </summary>
    [Test]
    public void AQuietLinesBoldPart_WearsTheThemesWordColour() =>
        Assert.That(FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/base/_elements.scss"),
            Does.Contain(".muted strong { color: var(--bs-body-color); }"));

    /// <summary>A term list draws each entry's names as code and its sentence, with its own code as code.</summary>
    [Test]
    public void ATermList_DrawsEachNameAndItsSentence()
    {
        using var ctx = new BunitContext();
        Term[] terms =
        [
            new(["LouisAgent.Core"], "The engine: the tool loop."),
            new(["LouisAgent.Core.Ollama", "LouisAgent.Core.OpenAi"], "In `src/engine`, one model each.")
        ];

        var cut = ctx.Render<TermList>(parameters => parameters.Add(list => list.Terms, terms));
        var items = cut.FindAll("ul.terms > li");

        Assert.Multiple(() =>
        {
            Assert.That(items, Has.Count.EqualTo(2));
            Assert.That(items[1].QuerySelectorAll(".term-names code").Select(code => code.TextContent),
                Is.EqualTo(new[] { "LouisAgent.Core.Ollama", "LouisAgent.Core.OpenAi" }));
            Assert.That(items[1].QuerySelector(".term-text code")!.TextContent, Is.EqualTo("src/engine"));
            Assert.That(items[0].QuerySelector(".term-text")!.TextContent, Is.EqualTo("The engine: the tool loop."));
        });
    }

    /// <summary>
    /// A step's number stands centred beside its words, however many lines they run to (Louis: "not centered"), laid
    /// out by Bootstrap's own classes (ADR 0085), and the number never shrinks.
    /// </summary>
    [Test]
    public void AStepsNumber_IsCentredBesideItsWords()
    {
        using var ctx = new BunitContext();
        Step[] steps = [new("Copy the settings.", "Copy `.env.example` to `.env`."), new("Run it.", "Type `dotnet run`.")];

        var cut = ctx.Render<Steps>(parameters => parameters.Add(list => list.Items, steps));
        var items = cut.FindAll("ol.steps > li");

        Assert.Multiple(() =>
        {
            Assert.That(items, Has.Count.EqualTo(2));
            Assert.That(items.Select(item => item.ClassList), Has.All.Contains("d-flex").And.All.Contains("align-items-center"));
            Assert.That(items[1].QuerySelector(".step-number")!.ClassList, Does.Contain("flex-shrink-0"));
            Assert.That(items[1].QuerySelector(".step-number")!.TextContent, Is.EqualTo("2"));
        });
    }
}
