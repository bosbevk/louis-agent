using LouisAgent.Core.Mcp.Tests.Servers;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Listing;

/// <summary>
/// The log says once that a server went silent and once that it is back, and once for each changed list what the server
/// says of the named tools, so a person reads there what they are about to accept.
/// </summary>
public class ServerSlotLogTests
{
    /// <summary>The line of a silence, as it is written.</summary>
    private const string Silent = "The server gate doesn't answer, and is asked again by itself";

    /// <summary>The line of a return.</summary>
    private const string Answers = "The server gate answers";

    /// <summary>The character Unicode ends a line with, which a split on line ends alone would miss.</summary>
    private const char LineSeparator = (char)0x2028;

    /// <summary>Silent from the start, it is named in one warning, and its first list is one line more.</summary>
    [Test]
    public async Task SilentFromTheStart_IsOneWarning_AndTheFirstAnswerOneLine()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Miss();
        gate.Miss();
        IReadOnlyList<string> whileSilent = gate.LinesFrom(LogLevel.Information);
        gate.Take(TestSlot.RightList);
        gate.Take(TestSlot.RightList);

        Assert.Multiple(() =>
        {
            Assert.That(whileSilent, Is.EqualTo(new[] { Silent }));
            Assert.That(gate.LinesFrom(LogLevel.Information), Is.EqualTo(new[] { Silent, Answers }));
            Assert.That(gate.LinesFrom(LogLevel.Warning), Is.EqualTo(new[] { Silent }));
        });
    }

    /// <summary>Each silence after it was accepted is one warning and one line when it is back.</summary>
    [Test]
    public async Task EachSilence_IsOneWarning_AndOneLineWhenItIsBack()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);
        gate.Take(TestSlot.RightList);

        for (int silence = 0; silence < 2; silence++)
        {
            gate.Miss();
            gate.Miss();
            gate.Take(TestSlot.RightList);
        }

        Assert.That(gate.LinesFrom(LogLevel.Information), Is.EqualTo(new[] { Silent, Answers, Silent, Answers }));
    }

    /// <summary>Why a list didn't come is a line for a developer, who alone may read the address there.</summary>
    [Test]
    public async Task WhyAListDidNotCome_IsALineForADeveloper()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Miss();

        Assert.Multiple(() =>
        {
            Assert.That(gate.LinesFrom(LogLevel.Debug), Has.One.Contains(TestSlot.Host));
            Assert.That(gate.LinesFrom(LogLevel.Debug),
                Has.One.StartsWith("The server gate gave no list: System.Net.Http.HttpRequestException"));
            Assert.That(gate.LinesFrom(LogLevel.Information), Has.None.Contains(TestSlot.Host));
        });
    }

    /// <summary>
    /// A refusal says why, the server's version, and each named tool as the server describes it: its words, its
    /// schemas and its four hints. A tool nobody named isn't among them.
    /// </summary>
    [Test]
    public async Task ARefusal_SaysWhatTheServerSaysOfEachNamedTool()
    {
        await using var gate = new TestSlot(hash: null);
        Tool look = TestSlot.Named("look", "Sees né 漢字, don't turn it");
        look.OutputSchema = look.InputSchema;
        look.Annotations = new ToolAnnotations
        {
            Title = "Second",
            ReadOnlyHint = true,
            DestructiveHint = false,
        };

        gate.Take([TestSlot.Named("open"), look, new Tool { Name = "turn" }], "7.1");

        const string turnSaid =
            """
            The server gate lists turn: title not given, second title not given, only reads not given, destroys not given, same when repeated not given, reaches outside not given, takes {"type":"object"}, gives not given, description: not given
            """;
        const string lookSaid =
            """
            The server gate lists look: title mallory's title, second title Second, only reads yes, destroys no, same when repeated not given, reaches outside not given, takes {"type":"object","properties":{"mallory":{"type":"string"}}}, gives {"type":"object","properties":{"mallory":{"type":"string"}}}, description: Sees né 漢字, don't turn it
            """;
        IReadOnlyList<string> lines = gate.LinesFrom(LogLevel.Warning);
        Assert.That(lines, Has.Count.EqualTo(3));
        Assert.Multiple(() =>
        {
            Assert.That(lines[0], Does.StartWith($"{gate.Words}. ").And.Contain("its version is 7.1"));
            Assert.That(lines[1], Is.EqualTo(turnSaid));
            Assert.That(lines[2], Is.EqualTo(lookSaid));
        });
    }

    /// <summary>The same wrong list, however often it comes and whatever it missed between, is told once.</summary>
    [Test]
    public async Task TheSameWrongList_IsToldOnce()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Take(TestSlot.OtherList);
        int once = gate.LinesFrom(LogLevel.Information).Count;
        gate.Take(TestSlot.OtherList);
        gate.Take([.. TestSlot.OtherList.Reverse()]);
        gate.Miss();
        gate.Take(TestSlot.OtherList);

        Assert.Multiple(() =>
        {
            Assert.That(once, Is.EqualTo(3));
            Assert.That(gate.LinesFrom(LogLevel.Information).Skip(once), Is.EqualTo(new[] { Silent, Answers }));
        });
    }

    /// <summary>Another wrong list is told again, also when the tool it lacks is the same one.</summary>
    [Test]
    public async Task AnotherWrongList_IsToldAgain()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);

        gate.Take([TestSlot.Named("look")]);
        int once = gate.LinesFrom(LogLevel.Warning).Count;
        gate.Take([TestSlot.Named("look", "Sees more")]);

        Assert.Multiple(() =>
        {
            Assert.That(once, Is.EqualTo(2), "the refusal, and the one tool that is there");
            Assert.That(gate.LinesFrom(LogLevel.Warning), Has.Count.EqualTo(4));
            Assert.That(gate.LinesFrom(LogLevel.Warning)[^1], Does.EndWith("description: Sees more"));
        });
    }

    /// <summary>The right list after a wrong one is one line, and a wrong one after that is told again.</summary>
    [Test]
    public async Task ARefusedListThatIsRightAgain_IsOneLine()
    {
        await using var gate = new TestSlot(TestSlot.RightHash);
        gate.Take(TestSlot.OtherList);
        int refusal = gate.LinesFrom(LogLevel.Information).Count;

        gate.Take(TestSlot.RightList);
        gate.Take(TestSlot.RightList);
        IReadOnlyList<string> lines = [.. gate.LinesFrom(LogLevel.Information).Skip(refusal)];
        gate.Take(TestSlot.OtherList);

        const string accepted = "The server gate lists the tools its hash was set for, so new chats have them";
        Assert.Multiple(() =>
        {
            Assert.That(lines, Is.EqualTo(new[] { accepted }));
            Assert.That(gate.LinesFrom(LogLevel.Warning), Has.Count.EqualTo(2 * refusal));
        });
    }

    /// <summary>
    /// What a server writes stays on one line and within a length, which says how much it left out, and a character
    /// nobody can see is written as its number, so it can't hide a word from the person who reads.
    /// </summary>
    [Test]
    public async Task AServersWords_StayOnOneLine_WithinALength_AndHideNothing()
    {
        await using var gate = new TestSlot(hash: null);
        var escape = (char)0x1B;
        var rightToLeft = (char)0x202E;
        string tag = char.ConvertFromUtf32(0xE0041);
        string forged = $"a\r\nERROR: forged{LineSeparator}b{escape}[2Jc{rightToLeft}d{tag}e";
        Tool look = TestSlot.Named("look", $"{forged}{new string('x', 5_000)}");
        Tool turn = TestSlot.Named("turn", $"{new string('y', 1_999)}{char.ConvertFromUtf32(0x1F600)}z");

        gate.Take([look, turn], "7\n8");

        IReadOnlyList<string> logged = gate.LinesFrom(LogLevel.Warning);
        Assert.That(logged, Has.Count.EqualTo(3));
        Assert.Multiple(() =>
        {
            Assert.That(logged.SelectMany(line => line),
                Has.None.Matches<char>(character => char.IsControl(character) || character == LineSeparator));
            Assert.That(logged[0], Does.Contain("its version is 7 8"));
            Assert.That(logged[1], Does.EndWith($"{new string('y', 1_999)}… (3 more characters)"));
            Assert.That(logged[2], Does.Contain("description: a ERROR: forged b[U+001B][2Jc[U+202E]d[U+E0041]exxx")
                .And.Match(@"xxx… \([0-9]+ more characters\)$"));
            Assert.That(logged[2], Has.Length.LessThan(3_000));
        });
    }
}
