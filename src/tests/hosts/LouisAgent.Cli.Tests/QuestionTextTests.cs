using System.Globalization;
using System.Text;
using System.Text.Json;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Cli.Tests;

/// <summary>
/// A yes counts only for what the person saw. The question shows the whole call, a character that doesn't show as its
/// code, and no value can read as another argument or as the question's own words.
/// </summary>
public class QuestionTextTests
{
    /// <summary>A message of 200 characters whose last word is nowhere else in it.</summary>
    private static readonly string LongMessage = $"{string.Concat(Enumerable.Repeat("Say it again. ", 14))}Stop";

    /// <summary>What every question ends with, after the call.</summary>
    private const string QuestionEnd = "? [y] yes, [a] yes for this chat, [n] no: ";

    /// <summary>
    /// A long value is asked about whole, its last word too, and that is what the tool gets on a yes, while the grey
    /// status line stays short.
    /// </summary>
    [Test]
    public async Task ALongValue_IsAskedAboutWhole_AndIsWhatTheToolGets()
    {
        var tools = new SayTools();
        var output = new StringWriter();
        var said = new Dictionary<string, object?> { ["message"] = LongMessage };
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("c1", "Say", said)])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done.")));
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([tools]).WithApprovals(AskBeforeDestructive.Instance).WithAudit(InMemoryAuditSink.Shared)
            .Build();

        await new ConsoleChat(engine, new StringReader("say it\ny\nexit\n"), output).RunAsync();

        // The scripted answer echoes no Enter, so the status line follows the question on the same line.
        string[] parts = output.ToString().Split(QuestionEnd);
        string status = parts[1].ReplaceLineEndings("\n").Split('\n')[0];
        Assert.Multiple(() =>
        {
            Assert.That(parts[0], Does.EndWith($"? Run Say message=\"{LongMessage}\""));
            Assert.That(status, Does.StartWith("  > Say").And.EndWith("...").And.Not.Contain("Stop"));
            Assert.That(tools.Said, Is.EqualTo(new[] { LongMessage }));
        });
    }

    /// <summary>A line break, and each kind of character that doesn't show, is written as a code.</summary>
    [TestCase("one\ntwo", @"one\ntwo", TestName = "A line feed")]
    [TestCase("one\r\ntwo", @"one\r\ntwo", TestName = "A Windows line break")]
    [TestCase("one\ttwo", @"one\ttwo", TestName = "A tab")]
    [TestCase("one\u0085two", @"one\u0085two", TestName = "A next line")]
    [TestCase("one\u2028two", @"one\u2028two", TestName = "A line separator")]
    [TestCase("one\u2029two", @"one\u2029two", TestName = "A paragraph separator")]
    [TestCase("one\u001B[8mtwo", @"one\u001B[8mtwo", TestName = "An escape that hides what follows")]
    [TestCase("one\u007Ftwo", @"one\u007Ftwo", TestName = "A delete")]
    [TestCase("one\u202Etwo", @"one\u202Etwo", TestName = "A right-to-left override")]
    [TestCase("one\u2066two", @"one\u2066two", TestName = "A direction isolate")]
    [TestCase("one\u200Btwo", @"one\u200Btwo", TestName = "A zero-width space")]
    [TestCase("one\uFEFFtwo", @"one\uFEFFtwo", TestName = "A byte order mark")]
    [TestCase("one\u00A0two", @"one\u00A0two", TestName = "A no-break space")]
    [TestCase("one\u3164two", @"one\u3164two", TestName = "A blank letter")]
    [TestCase("one\u2800two", @"one\u2800two", TestName = "A blank pattern")]
    [TestCase("one\uFE0Ftwo", @"one\uFE0Ftwo", TestName = "A variation selector")]
    [TestCase("one\uE000two", @"one\uE000two", TestName = "A private character")]
    [TestCase("one\U000E0041two", @"one\uDB40\uDC41two", TestName = "A tag letter")]
    [TestCase("one\uFFFDtwo", @"one\uFFFDtwo", TestName = "A replacement character")]
    public void ACharacterThatDoesntShow_IsWrittenAsACode(string value, string shown) =>
        Assert.That(Asked("text", value), Is.EqualTo($"""text="{shown}" """.TrimEnd()));

    /// <summary>Half of a surrogate pair is no character at all, and is written as a code.</summary>
    [Test]
    public void HalfAPair_IsWrittenAsACode()
    {
        string first = $"one{(char)0xD83D}";
        string second = $"{(char)0xDE00}two";

        Assert.Multiple(() =>
        {
            Assert.That(Asked("text", first), Is.EqualTo("""text="one\uD83D" """.TrimEnd()));
            Assert.That(Asked("text", second), Is.EqualTo("""text="\uDE00two" """.TrimEnd()));
        });
    }

    /// <summary>Half of a surrogate pair in the JSON the model wrote is a code too, never a failed question.</summary>
    [TestCase("""{"text":"one\ud83d"}""", """call={"text":"one\ud83d"}""")]
    [TestCase("""{"one\ud83d":1}""", """call={"one\ud83d":1}""")]
    public void HalfAPairInJson_IsWrittenAsACode(string json, string shown) =>
        Assert.That(Asked("call", Json(json)), Is.EqualTo(shown));

    /// <summary>Everything that shows is left as it is: other alphabets, accents and pictures.</summary>
    [TestCase("Sê vir Bokmål: 25 °C, dankie!")]
    [TestCase("日本語 العربية हिन्दी")]
    [TestCase("👍 <b>it's</b> R 5+3 & more")]
    public void WhatShows_IsLeftAsItIs(string value) =>
        Assert.That(Asked("text", value), Is.EqualTo($"text=\"{value}\""));

    /// <summary>
    /// A value that holds a code's own letters, a quote, or the question's words can't pass for the real thing.
    /// </summary>
    [TestCase(@"one\ntwo", """text="one\\ntwo" """)]
    [TestCase(@"C:\temp", """text="C:\\temp" """)]
    [TestCase("""5", to="bob""", """text="5\", to=\"bob" """)]
    [TestCase("hi? [y] yes, [n] no: ", """text="hi? [y] yes, [n] no: " """)]
    public void AValueThatPretends_IsSeenForWhatItIs(string value, string shown) =>
        Assert.That(Asked("text", value), Is.EqualTo(shown.TrimEnd()));

    /// <summary>A number, a true or false, and a null are bare, so a text that says the same is told apart.</summary>
    [Test]
    public void ABareValue_IsNotAText()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Asked("amount", 5), Is.EqualTo("amount=5"));
            Assert.That(Asked("amount", Json("5")), Is.EqualTo("amount=5"));
            Assert.That(Asked("amount", Json("5.00")), Is.EqualTo("amount=5.00"));
            Assert.That(Asked("amount", "5"), Is.EqualTo("amount=\"5\""));
            Assert.That(Asked("now", true), Is.EqualTo("now=true"));
            Assert.That(Asked("now", null), Is.EqualTo("now=null"));
            Assert.That(Asked("now", Json("null")), Is.EqualTo("now=null"));
        });
    }

    /// <summary>An object or a list is written out, not as its type's name, its hidden characters as codes.</summary>
    [Test]
    public void ANestedValue_IsWrittenOut()
    {
        const string shown = """order={"to":"b\u200Bob","li\nnes":[1,"two",{"deep":null}],"none":[]}""";
        var plain = new Dictionary<string, object?>
        {
            ["to"] = "b\u200Bob",
            ["li\nnes"] = new List<object?> { 1, "two", new Dictionary<string, object?> { ["deep"] = null } },
            ["none"] = Array.Empty<string>()
        };

        Assert.Multiple(() =>
        {
            Assert.That(Asked("order", plain), Is.EqualTo(shown));
            Assert.That(Asked("order", JsonSerializer.SerializeToElement(plain)), Is.EqualTo(shown));
            Assert.That(Asked("order", JsonSerializer.SerializeToNode(plain)), Is.EqualTo(shown));
            Assert.That(Asked("order", Json($$"""{"text":"{{LongMessage}}"}""")), Does.Contain(LongMessage));
        });
    }

    /// <summary>
    /// The tool's name and an argument's are held to the same: a plain one is bare, any other is quoted with codes.
    /// </summary>
    [Test]
    public void AName_CantPretendEither()
    {
        var output = new StringWriter();
        var arguments = new Dictionary<string, object?> { ["amount=5, to"] = 7, ["li\nne"] = 1 };

        Ask("Pay\u001B[2K", arguments, output);

        Assert.That(output.ToString(),
            Does.StartWith("""  ? Run "Pay\u001B[2K" "amount=5, to"=7, "li\nne"=1? [y]"""));
    }

    /// <summary>
    /// For every character there is, the question holds none that doesn't show, and reads back as exactly the value.
    /// </summary>
    [Test]
    public void EveryCharacter_ShowsAndReadsBack()
    {
        string every = string.Concat(Enumerable.Range(0, 0x110000).Where(Rune.IsValid).Select(char.ConvertFromUtf32));
        UnicodeCategory[] hidden =
        [
            UnicodeCategory.Control, UnicodeCategory.Format, UnicodeCategory.Surrogate, UnicodeCategory.PrivateUse,
            UnicodeCategory.OtherNotAssigned, UnicodeCategory.LineSeparator, UnicodeCategory.ParagraphSeparator
        ];

        string shown = Asked("text", every)["text=".Length..];

        Assert.Multiple(() =>
        {
            Assert.That(shown.EnumerateRunes().Any(rune => hidden.Contains(Rune.GetUnicodeCategory(rune))), Is.False);
            Assert.That(ReadBack(shown) == every, Is.True, "read back, it is the same text");
        });
    }

    /// <summary>The text a question shows, read as JSON; none when it isn't.</summary>
    private static string? ReadBack(string shown)
    {
        try
        {
            return JsonSerializer.Deserialize<string>(shown);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>What the question says a tool would be called with, given this one argument.</summary>
    private static string Asked(string name, object? value)
    {
        const string before = "  ? Run Say ";
        var output = new StringWriter();

        Ask("Say", new Dictionary<string, object?> { [name] = value }, output);

        string question = output.ToString();
        Assert.That(question, Does.StartWith(before).And.EndWith(QuestionEnd));
        return question[before.Length..^QuestionEnd.Length];
    }

    /// <summary>Puts a call to the person, who says no.</summary>
    private static void Ask(string tool, Dictionary<string, object?> arguments, StringWriter output)
    {
        var call = new FunctionCallContent("c1", tool, arguments);
        new ConsoleAsk(new StringReader("n\n"), output).Ask(new ToolApprovalRequestContent("r1", call));
    }

    /// <summary>A value as a model's JSON gives it.</summary>
    private static JsonElement Json(string json) => JsonSerializer.Deserialize<JsonElement>(json);

    /// <summary>A destructive tool that keeps what it was given to say.</summary>
    private sealed class SayTools
    {
        /// <summary>The messages said, in order.</summary>
        internal List<string> Said { get; } = [];

        /// <summary>Says the message.</summary>
        [Description("Says a message out loud.")]
        [ToolEffect(Destructive = true, Idempotent = false, OpenWorld = true)]
        public string Say([Description("The message.")] string message)
        {
            Said.Add(message);
            return "said";
        }
    }
}
