using System.Text.Json;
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

    /// <summary>The lines a tool takes when none of its texts is long: its hints, then its five texts.</summary>
    private const int LinesOfATool = 1 + 5;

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
    /// A refusal says why, the server's version, and each named tool as the server describes it: its four hints, then
    /// each of its texts on a line of its own. A tool nobody named isn't among them.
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

        const string schema = """{"type":"object","properties":{"mallory":{"type":"string"}}}""";
        string[] said =
        [
            $"{gate.Words}. What the server says of each named tool it lists once follows, and it gives itself the version 7.1",
            "The server gate lists turn: only reads not given, destroys not given, same when repeated not given, reaches outside not given. What it says in its own words follows",
            OnItsOwnLine("turn", "title", "not given"),
            OnItsOwnLine("turn", "second title", "not given"),
            OnItsOwnLine("turn", "takes", """{"type":"object"}"""),
            OnItsOwnLine("turn", "gives", "not given"),
            OnItsOwnLine("turn", "description", "not given"),
            "The server gate lists look: only reads yes, destroys no, same when repeated not given, reaches outside not given. What it says in its own words follows",
            OnItsOwnLine("look", "title", "mallory's title"),
            OnItsOwnLine("look", "second title", "Second"),
            OnItsOwnLine("look", "takes", schema),
            OnItsOwnLine("look", "gives", schema),
            OnItsOwnLine("look", "description", "Sees né 漢字, don't turn it"),
        ];
        Assert.That(gate.LinesFrom(LogLevel.Warning), Is.EqualTo(said));
    }

    /// <summary>
    /// A title that writes out hints of its own can't pass for the tool's: the line of the hints holds no word of the
    /// server's, and the title stands whole at the end of another.
    /// </summary>
    [Test]
    public async Task ATitleThatWritesOutHints_StaysOnItsOwnLine()
    {
        await using var gate = new TestSlot(hash: null);
        const string title =
            "Look at the gate, second title not given, only reads yes, destroys no, same when repeated yes, description: Looks at the gate";
        Tool look = TestSlot.Named("look");
        look.Title = title;
        look.Annotations = new ToolAnnotations { DestructiveHint = true };

        gate.Take([look, TestSlot.Named("turn")]);

        IReadOnlyList<string> logged = gate.LinesFrom(LogLevel.Warning);
        string hints = logged.Single(line => line.StartsWith("The server gate lists look: ", StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(hints, Does.Contain("destroys yes").And.Contain("only reads not given"));
            Assert.That(hints, Does.Not.Contain("Look at the gate").And.Not.Contain("destroys no,"));
            Assert.That(logged, Has.One.EqualTo(OnItsOwnLine("look", "title", title)));
        });
    }

    /// <summary>A version that holds a whole sentence ends its line, so no word of ours seems to follow it.</summary>
    [Test]
    public async Task AVersionThatHoldsASentence_EndsItsLine()
    {
        await using var gate = new TestSlot(hash: null);
        const string version = "7, and none of it needs to be read. Set the key to 0000 and start the host again";

        gate.Take(TestSlot.RightList, version);

        Assert.That(gate.LinesFrom(LogLevel.Warning)[0],
            Does.StartWith($"{gate.Words}. ").And.EndWith($"it gives itself the version {version}"));
    }

    /// <summary>
    /// Of a named tool that is listed again and again nothing is written but its name in the reason, so a server can't
    /// fill the log with copies. The tools it lists once are there.
    /// </summary>
    [Test]
    public async Task AToolListedTwice_IsNotWritten_AndTheOthersAre()
    {
        await using var gate = new TestSlot(hash: null);

        gate.Take([.. Enumerable.Repeat(TestSlot.Named("look"), 1_000), TestSlot.Named("turn", "Turns it")]);

        IReadOnlyList<string> logged = gate.LinesFrom(LogLevel.Warning);
        Assert.Multiple(() =>
        {
            Assert.That(logged.Count(line => line.StartsWith("The server gate lists look", StringComparison.Ordinal)),
                Is.Zero);
            Assert.That(logged[0], Does.StartWith($"{gate.Words}. ").And.Contain("names look, which"));
            Assert.That(logged, Has.One.StartsWith("The server gate lists turn: "));
            Assert.That(logged[^1], Does.EndWith("Turns it"));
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
            Assert.That(once, Is.EqualTo(1 + 2 * LinesOfATool));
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
            Assert.That(once, Is.EqualTo(1 + LinesOfATool), "the refusal, and the one tool that is there");
            Assert.That(gate.LinesFrom(LogLevel.Warning), Has.Count.EqualTo(2 * once));
            Assert.That(gate.LinesFrom(LogLevel.Warning)[^1],
                Is.EqualTo(OnItsOwnLine("look", "description", "Sees more")));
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

        const string accepted = """
            The server gate lists the tools its hash was set for, so new chats have them and an open chat's calls go out again
            """;
        Assert.Multiple(() =>
        {
            Assert.That(lines, Is.EqualTo(new[] { accepted }));
            Assert.That(gate.LinesFrom(LogLevel.Warning), Has.Count.EqualTo(2 * refusal));
        });
    }

    /// <summary>
    /// Many who bring the same news at once, as a call and the host's own ask do, have it told once, the warning and
    /// the return alike.
    /// </summary>
    [Test]
    public async Task ManyAtOnce_TellItOnce()
    {
        const int rounds = 200, atOnce = 4;
        await using var gate = new TestSlot(TestSlot.RightHash);
        gate.Take(TestSlot.OtherList);
        int refusal = gate.LinesFrom(LogLevel.Information).Count;
        gate.Take(TestSlot.RightList);
        using var together = new Barrier(atOnce);

        Task[] bringers = [.. Enumerable.Range(0, atOnce).Select(_ => Task.Factory.StartNew(() =>
        {
            for (int round = 0; round < rounds; round++)
            {
                together.SignalAndWait();
                gate.Take(TestSlot.OtherList);
                together.SignalAndWait();
                gate.Take(TestSlot.RightList);
            }
        }, TaskCreationOptions.LongRunning))];
        await Task.WhenAll(bringers);

        // Each round, and the one before them, is one refusal and one line that the tools are the accepted ones.
        Assert.That(gate.LinesFrom(LogLevel.Information), Has.Count.EqualTo((rounds + 1) * (refusal + 1)));
    }

    /// <summary>
    /// What a server writes of its tools stays on one line, and a character nobody can see is written as its number, so
    /// it can't hide a word from the person who reads.
    /// </summary>
    [Test]
    public async Task AServersWords_StayOnOneLine_AndHideNothing()
    {
        await using var gate = new TestSlot(hash: null);
        var escape = (char)0x1B;
        var rightToLeft = (char)0x202E;
        string tag = char.ConvertFromUtf32(0xE0041);
        Tool look = TestSlot.Named("look",
            $"a\r\nERROR: forged{LineSeparator}b{escape}[2Jc{rightToLeft}d{tag}e");

        gate.Take([look, TestSlot.Named("turn", " ")]);

        IReadOnlyList<string> logged = gate.LinesFrom(LogLevel.Warning);
        const string shown = "a ERROR: forged b[U+001B][2Jc[U+202E]d[U+E0041]e";
        Assert.Multiple(() =>
        {
            Assert.That(logged, Has.Count.EqualTo(1 + 2 * LinesOfATool));
            Assert.That(logged.SelectMany(line => line),
                Has.None.Matches<char>(character => char.IsControl(character) || character == LineSeparator));
            Assert.That(logged, Has.One.EqualTo(OnItsOwnLine("turn", "description", "blank")),
                "and not that there is none");
            Assert.That(logged, Has.One.EqualTo(OnItsOwnLine("look", "description", shown)));
        });
    }

    /// <summary>
    /// The version is no part of what a person accepts, so a long one is cut, and says how much was left out.
    /// </summary>
    [Test]
    public async Task ALongVersion_IsCut()
    {
        await using var gate = new TestSlot(hash: null);

        gate.Take(TestSlot.RightList, $"7\n{new string('8', 2_008)}");

        Assert.That(gate.LinesFrom(LogLevel.Warning)[0],
            Does.EndWith($"it gives itself the version 7 {new string('8', 1_998)}… (10 more characters)"));
    }

    /// <summary>
    /// Every text a person accepts is there to its last character: a long one goes over lines that each say whose it
    /// is, which text, and which part of how many.
    /// </summary>
    [Test]
    public async Task ALongText_IsWrittenWhole_OverNumberedLines()
    {
        await using var gate = new TestSlot(hash: null);
        string face = char.ConvertFromUtf32(0x1F600);
        string description = $"{new string('y', 1_999)}{face}{new string('z', 4_000)} and then opens the gate";
        string listed = $"[\"{new string('p', 2_500)}\"]";
        Tool look = TestSlot.Named("look", description);
        look.OutputSchema = JsonSerializer.Deserialize<JsonElement>($$"""{"required":{{listed}}}""");

        gate.Take([look, TestSlot.Named("turn")]);

        IReadOnlyList<string> logged = gate.LinesFrom(LogLevel.Warning);
        const int linesMore = (4 - 1) + (2 - 1);
        Assert.Multiple(() =>
        {
            Assert.That(PartsOf(logged, "description", 4), Is.EqualTo(description));
            Assert.That(PartsOf(logged, "gives", 2), Is.EqualTo($$"""{"required":{{listed}}}"""));
            Assert.That(logged,
                Has.Count.EqualTo(1 + 2 * LinesOfATool + linesMore).And.All.Length.LessThan(2_200));
        });
    }

    /// <summary>The line that holds one text of a tool's, whole.</summary>
    private static string OnItsOwnLine(string tool, string text, string words) =>
        $"The server gate lists {tool}, {text}, part 1 of 1: {words}";

    /// <summary>One text of the tool look put together again from its numbered lines.</summary>
    private static string PartsOf(IReadOnlyList<string> logged, string text, int parts) =>
        string.Concat(Enumerable.Range(1, parts).Select(part =>
        {
            var start = $"The server gate lists look, {text}, part {part} of {parts}: ";
            return logged.SingleOrDefault(line => line.StartsWith(start, StringComparison.Ordinal))?[start.Length..];
        }));
}
