using System.Reflection;
using LouisAgent.Cli.Screens.Rich;
using LouisAgent.Cli.Screens.Rich.Boxes;
using LouisAgent.Cli.Screens.Rich.Brand;
using LouisAgent.Cli.Tests.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;
using SpectreText = Spectre.Console.Text;

namespace LouisAgent.Cli.Tests.Screens.Rich;

/// <summary>
/// Whatever a model or a tool puts in a drawing or a piece of text, the terminal gets it as text, in the chat's own
/// colours and no others.
/// </summary>
public class DrawingTests
{
    /// <summary>Makes what follows it invisible.</summary>
    private const string Hide = "\u001B[8m";

    /// <summary>What hides nothing any more: the same text with its escape as a code.</summary>
    private const string Shown = @"one\u001B[8mtwo";

    /// <summary>
    /// A drawing with something in it that drives a terminal, wherever in the drawing it stands: it shows as text, or,
    /// for a link's address, not at all.
    /// </summary>
    [TestCaseSource(nameof(HostileDrawings))]
    public void EveryDrawing_LeavesOnlyKnownCodes(IRenderable drawing, string shown)
    {
        var terminal = new FakeTerminal(80);

        new RichConsole(terminal, 80).Draw(drawing);

        Assert.That(terminal.UnknownCodes, Is.Empty);
        Assert.That(string.Join('\n', terminal.ReadRows()), Does.Contain(shown));
    }

    /// <summary>Text that is written as it comes in, outside any drawing, is held to the same.</summary>
    [Test]
    public void EveryPieceOfText_LeavesOnlyKnownCodes()
    {
        var terminal = new FakeTerminal(80);

        new RichConsole(terminal, 80).Write($"one{Hide}two", ScreenColours.Quiet);

        Assert.That(terminal.UnknownCodes, Is.Empty);
        Assert.That(terminal.ReadRows(), Is.EqualTo(new[] { Shown }));
    }

    /// <summary>
    /// Pieces in one colour open it once and close it once, so a picture cut in two between them is whole again.
    /// </summary>
    [Test]
    public void PiecesInOneColour_OpenAndCloseItOnce()
    {
        var output = new StringWriter();
        var console = new RichConsole(output, 80);

        console.Write($"one{"👍"[..1]}", ScreenColours.Quiet);
        console.Write($"{"👍"[1..]}two", ScreenColours.Quiet);
        console.Write("!", ScreenColours.Plain);

        Assert.That(output.ToString(), Is.EqualTo("\u001B[90mone👍two\u001B[0m!"));
    }

    /// <summary>
    /// A drawing starts in no colour, and after all of the text that came before it, louis-agent's own drawings too.
    /// </summary>
    [Test]
    public void ADrawing_ComesAfterTheText_AndInNoColourOfIts([Values] bool isBrand)
    {
        var output = new StringWriter();
        var console = new RichConsole(output, 80, showsTrueColour: true);
        Action<IRenderable> draw = isBrand ? console.DrawBrand : console.Draw;

        console.Write("one\r", ScreenColours.Quiet);
        draw(new SpectreText("two"));
        console.Write("three\r", ScreenColours.Plain);
        draw(new SpectreText("four"));

        Assert.That(output.ToString(), Is.EqualTo("\u001B[90mone\\r\u001B[0mtwothree\\rfour"));
    }

    /// <summary>
    /// A drawing ends its last row, so a log message that waited for the row before it comes right under the drawing.
    /// </summary>
    [Test]
    public void ALogThatWaits_ComesUnderTheDrawing([Values] bool isBrand)
    {
        var output = new StringWriter();
        var console = new RichConsole(output, 80, showsTrueColour: true);
        Action<IRenderable> draw = isBrand ? console.DrawBrand : console.Draw;

        console.Write("one ", ScreenColours.Plain);
        console.TryWriteLog("[INFO] late");
        draw(new CellRows("two", ScreenColours.Plain));

        Assert.That(output.ToString().ReplaceLineEndings("\n"), Is.EqualTo("one two\n[INFO] late\n"));
    }

    /// <summary>Once the terminal is given back nothing is drawn on it, in louis-agent's own colours either.</summary>
    [Test]
    public void OnceClosed_NothingIsDrawn([Values] bool isBrand)
    {
        var output = new StringWriter();
        var console = new RichConsole(output, 80, showsTrueColour: true);
        Action<IRenderable> draw = isBrand ? console.DrawBrand : console.Draw;
        console.Dispose();
        string closed = output.ToString();

        draw(new SpectreText("two"));

        Assert.That(output.ToString(), Is.EqualTo(closed));
    }

    /// <summary>
    /// Outside louis-agent's own drawings a colour of 24 bits never reaches the terminal, whatever a drawing asks for,
    /// and where there are only sixteen it doesn't in those either.
    /// </summary>
    [TestCase(true, false, "\u001B[38;2;107;77;255mx\u001B[0m", TestName = "Violet: in louis-agent's own drawing")]
    [TestCase(true, true, "\u001B[94mx\u001B[0m", TestName = "Violet: in any other drawing")]
    [TestCase(false, false, "\u001B[94mx\u001B[0m", TestName = "Violet: on a terminal with sixteen colours")]
    public void A24BitColour_IsForLouisAgentsOwnDrawings(bool showsTrueColour, bool isOther, string written)
    {
        var output = new StringWriter();
        var console = new RichConsole(output, 80, showsTrueColour);
        var violet = new SpectreText("x", new Style(new Color(107, 77, 255)));

        if (isOther) console.Draw(violet);
        else console.DrawBrand(violet);

        Assert.That(output.ToString(), Is.EqualTo(written));
    }

    /// <summary>
    /// What every colour on the screen means is said in the sixteen the person's theme has shades of its own for.
    /// </summary>
    [Test]
    public void EveryMeaning_HasAColourOfTheThemes()
    {
        var colours = typeof(ScreenColours).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Select(property => ((Style)property.GetValue(null)!).Foreground)
            .Where(colour => colour != Color.Default);

        Assert.That(colours, Is.Not.Empty.And.All
            .Matches<Color>(colour => colour == colour.ExactOrClosest(ColorSystem.Standard)));
    }

    /// <summary>Every colour the chat has a name for is one the terminal knows, in a text and in a drawing.</summary>
    [Test]
    public void EveryColour_IsOneTheTerminalKnows()
    {
        var colours = typeof(ScreenColours).GetProperties(BindingFlags.Public | BindingFlags.Static);
        var terminal = new FakeTerminal(80);
        var console = new RichConsole(terminal, 80);

        foreach (var colour in colours.Select(property => (Style)property.GetValue(null)!))
        {
            console.Write("x", colour);
            console.Draw(new SpectreText("x", colour));
        }

        Assert.Multiple(() =>
        {
            Assert.That(colours, Is.Not.Empty);
            Assert.That(terminal.UnknownCodes, Is.Empty);
        });
    }

    /// <summary>
    /// A box is as wide as it is told and no wider, and its right edge stays straight beside letters two cells wide.
    /// </summary>
    [Test]
    public void ABox_FitsTheWidthItIsGiven()
    {
        var terminal = new FakeTerminal(20);
        var text = new SpectreText("日本語のとても長いテキスト 👍 and more of it");

        new RichConsole(terminal, 20).Draw(new Panel(text));

        string[] box = [.. terminal.ReadRows().Where(row => row.Length > 0)];
        Assert.That(box, Has.Length.GreaterThan(3));
        Assert.That(box.Select(FakeTerminal.CountCells), Is.All.EqualTo(20));
    }

    /// <summary>
    /// Nothing reaches the terminal unless the thread that writes it holds the lock, so two threads can't write
    /// through each other.
    /// </summary>
    [Test]
    public void EveryWrite_HoldsTheLock()
    {
        var terminal = new FakeTerminal(80, showsTrueColour: true);
        var console = new RichConsole(terminal, 80, showsTrueColour: true);
        List<bool> held = [];
        terminal.Writing += () => held.Add(console.IsWriting);

        console.Write("one\r", ScreenColours.Quiet);
        console.Write("two\r", ScreenColours.Plain);
        console.Draw(new Panel(new SpectreText("three")));
        console.DrawBrand(new Mark(inTrueColour: true));

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.Not.Empty);
            Assert.That(held, Is.All.True);
            Assert.That(console.IsWriting, Is.False, "it lets go of it");
        });
    }

    /// <summary>Drawings that each hold something a terminal obeys, and how it shows once it is text.</summary>
    private static IEnumerable<TestCaseData> HostileDrawings()
    {
        // Spectre cuts it into words, and one alone that holds a code would measure as nothing and leave no room.
        var hostile = new SpectreText($"Run Pay amount=5? one{Hide}two");
        var table = new Table().AddColumn(new TableColumn(hostile)).AddRow(hostile);
        var link = new Paragraph("one", link: new Link($"https://example.test/{Hide}"));

        yield return Case(hostile, Shown, "a text");
        yield return Case(new Panel(hostile), Shown, "a text in a box");
        yield return Case(table, Shown, "a text in a table");
        yield return Case(link, "one", "a link");
        yield return Case(new ControlCode("\u001B[2J"), @"\u001B[2J", "a control piece");
        yield return Case(new Pieces("one\u009B8mtwo"), @"one\u009B8mtwo", "an escape in one character");
        yield return Case(new Pieces("one\rtwo"), @"one\rtwo", "a carriage return alone");
        yield return Case(new Pieces("one\btwo"), @"one\u0008two", "a backspace");
        yield return Case(new Pieces("one\u202Etwo"), @"one\u202Etwo", "a right-to-left override");
        yield return Case(new Pieces("one\u001B", "[8mtwo"), Shown, "a code cut in two pieces");
    }

    /// <summary>One drawing, what it shows, and what it is called in the test's name.</summary>
    private static TestCaseData Case(IRenderable drawing, string shown, string name) =>
        new TestCaseData(drawing, shown).SetArgDisplayNames(name);

    /// <summary>A drawing that hands over its text as it was given, with nothing cut or laid out first.</summary>
    private sealed class Pieces(params string[] pieces) : IRenderable
    {
        /// <inheritdoc/>
        public Measurement Measure(RenderOptions options, int maxWidth) => new(0, maxWidth);

        /// <inheritdoc/>
        public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) =>
            pieces.Select(piece => new Segment(piece));
    }
}
