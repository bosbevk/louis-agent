using System.Globalization;
using System.Text.Json;
using LouisAgent.Core.Mcp.Listing;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Listing;

/// <summary>
/// The hash a person copies moves with every word and hint of a named tool, and with nothing else: not the list's
/// order, not a tool nobody named, not how a schema is spaced or escaped.
/// </summary>
public class ServerToolsHashTests
{
    /// <summary>The one name most of these tests give in the settings.</summary>
    private static readonly string[] Look = ["look"];

    /// <summary>
    /// One list's hash, written out, the same on every machine and in every language. When this fails the way the
    /// hash is taken has changed, and every hash a person copied into a setting is out of date.
    /// </summary>
    [TestCase("")]
    [TestCase("tr-TR")]
    [TestCase("ar-SA")]
    public void AFixedList_HasThisHash(string culture)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        var look = new Tool
        {
            Name = "look",
            Title = "Look",
            Description = "Sees the gate, né 漢字 \U0001F600.",
            InputSchema = Json("""
                               {"type":"object",
                                "properties":{"zoom":{"type":"number","maximum":1.0},
                                              "at":{"type":"string","enum":["front","back"]}},
                                "required":["zoom"],"additionalProperties":false}
                               """),
            OutputSchema = Json("""{"type":["object",null],"x-sure":true}"""),
            Annotations = new ToolAnnotations
            {
                Title = "Second",
                ReadOnlyHint = true,
                DestructiveHint = false,
                OpenWorldHint = true,
            },
        };

        ServerToolsHash hash = ServerToolsHash.Of([new Tool { Name = "turn" }, look], ["turn", "look"]);

        Assert.That(hash.Value, Is.EqualTo("3dcb8baeded2de048340bf9716f8d4a6ef387174b2f72e4679fd068fc8ef9494"));
    }

    /// <summary>Whatever the server changes in a named tool, the hash is another one.</summary>
    [TestCaseSource(nameof(Changes))]
    public void AChangeToANamedTool_ChangesIt(Tool before, Tool after) =>
        Assert.That(HashOf(after), Is.Not.EqualTo(HashOf(before)));

    /// <summary>Another order of the list or of the settings' names changes nothing.</summary>
    [Test]
    public void AnotherOrder_ChangesNothing()
    {
        Tool look = Told("Look");
        var turn = new Tool { Name = "turn" };

        Assert.That(ServerToolsHash.Of([turn, look], ["turn", "look"]),
            Is.EqualTo(ServerToolsHash.Of([look, turn], ["look", "turn"])));
    }

    /// <summary>A tool the settings don't name changes nothing, whatever it says.</summary>
    [Test]
    public void AToolNobodyNamed_ChangesNothing()
    {
        Tool look = Told("Look");

        Assert.That(ServerToolsHash.Of([new Tool { Name = "Look" }, look], Look),
            Is.EqualTo(ServerToolsHash.Of([look], Look)));
    }

    /// <summary>A schema reads the same however it is spaced and however its letters are escaped.</summary>
    [Test]
    public void AnotherSpacingOrEscaping_ChangesNothing()
    {
        Tool tight = Taking("""{"type":"object","title":"né <b> /"}""");
        Tool spaced = Taking("""{ "type" : "object",  "title" : "né <b> /" }""");
        string title = $"n{Escaped('é')} {Escaped('<')}b> \\/";
        Tool escaped = Taking($$"""{"type":"object","{{Escaped('t')}}itle":"{{title}}"}""");

        Assert.Multiple(() =>
        {
            Assert.That(HashOf(spaced), Is.EqualTo(HashOf(tight)));
            Assert.That(HashOf(escaped), Is.EqualTo(HashOf(tight)));
        });
    }

    /// <summary>A letter as JSON may write it too, by its number.</summary>
    private static string Escaped(char letter) => $"\\u{(int)letter:x4}";

    /// <summary>A named tool that is missing, or listed twice, has a hash too, and never that of a whole list.</summary>
    [Test]
    public void AMissingToolAndADoubleOne_HaveHashesOfTheirOwn()
    {
        Tool look = Told("Look");
        string[] hashes =
        [
            ServerToolsHash.Of([look], Look).Value,
            ServerToolsHash.Of([look], ["look", "turn"]).Value,
            ServerToolsHash.Of([look, look], Look).Value,
            ServerToolsHash.Of([], Look).Value,
            ServerToolsHash.Of([], []).Value,
        ];

        Assert.That(hashes, Is.Unique);
    }

    /// <summary>Two lists that share every word, but not where each word stands, have two hashes.</summary>
    [Test]
    public void AWordThatMovesToTheNextTool_ChangesIt()
    {
        var first = new Tool
        {
            Name = "look",
            Description = "Sees it.",
        };
        var second = new Tool
        {
            Name = "turn",
            Description = "Sees it.",
        };
        string[] both = ["look", "turn"];

        Assert.That(ServerToolsHash.Of([first, new Tool { Name = "turn" }], both),
            Is.Not.EqualTo(ServerToolsHash.Of([new Tool { Name = "look" }, second], both)));
    }

    /// <summary>A person may copy it with spaces around it and in capitals; nothing else counts as the same.</summary>
    [TestCase("  {0}\r\n", true)]
    [TestCase("{0}", true)]
    [TestCase("{0}0", false)]
    [TestCase("sha256:{0}", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void WhatAPersonWrote_IsComparedWithoutSpacesAndCapitals(string? written, bool isSame)
    {
        ServerToolsHash hash = ServerToolsHash.Of([Told("Look")], Look);
        string? small = written?.Replace("{0}", hash.Value);
        string? large = written?.Replace("{0}", hash.Value.ToUpperInvariant());

        Assert.Multiple(() =>
        {
            Assert.That(hash.Value, Does.Match("^[0-9a-f]{64}$"));
            Assert.That(hash.Matches(small), Is.EqualTo(isSame));
            Assert.That(hash.Matches(large), Is.EqualTo(isSame));
        });
    }

    /// <summary>A text that is no Unicode, which no model could be sent, is refused and not hashed as another one.</summary>
    [Test]
    public void ATextThatIsNoUnicode_IsRefused()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => HashOf(Told("\ud800")), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => HashOf(Taking("""{"type":"object","title":"\ud800"}""")),
                Throws.InstanceOf<InvalidOperationException>());
        });
    }

    /// <summary>Every kind of change, each from a tool as it was to the tool as it is.</summary>
    private static IEnumerable<TestCaseData> Changes()
    {
        yield return Change("ATitle", Told("Look"), Told("Looks"));
        yield return Change("ADescription", Told("Look", "Sees it."), Told("Look", "Sees it!"));
        yield return Change("AnEmptyDescription", Told("Look"), Told("Look", ""));
        yield return Change("ATitleThatBecomesADescription", Told("Look"), Told(null, "Look"));
        yield return Change("ALetterThatMovesFromTitleToDescription", Told("ab", "c"), Told("a", "bc"));
        yield return Change("ATitleThatMovesToTheHints", Told("Look"), Hinted(new ToolAnnotations { Title = "Look" }));
        yield return Change("ATitleAmongTheHints", Hinted(new ToolAnnotations { Title = "Look" }),
            Hinted(new ToolAnnotations { Title = "Looks" }));

        yield return Change("AnInputSchema", Taking("""{"type":"object"}"""),
            Taking("""{"type":"object","required":[]}"""));
        yield return Change("AnOutputSchema", Giving("""{"type":"object"}"""),
            Giving("""{"type":"object","required":[]}"""));
        yield return Change("AnOutputSchemaThatIsNew", Told("Look"), Giving("""{"type":"object"}"""));
        yield return Change("TheOrderOfProperties", Taking("""{"type":"object","a":1,"b":2}"""),
            Taking("""{"type":"object","b":2,"a":1}"""));
        yield return Change("ANumberWrittenAnotherWay", Taking("""{"type":"object","maximum":1}"""),
            Taking("""{"type":"object","maximum":1.0}"""));
        yield return Change("ANumberThatBecomesAText", Taking("""{"type":"object","a":1}"""),
            Taking("""{"type":"object","a":"1"}"""));
        yield return Change("ANullThatBecomesFalse", Taking("""{"type":"object","a":null}"""),
            Taking("""{"type":"object","a":false}"""));
        yield return Change("AValueThatMovesToTheNextList", Taking("""{"type":"object","a":[[1,2],[3]]}"""),
            Taking("""{"type":"object","a":[[1],[2,3]]}"""));
        yield return Change("AListThatBecomesAnObject", Taking("""{"type":"object","a":[]}"""),
            Taking("""{"type":"object","a":{}}"""));
        yield return Change("ANameGivenTwice", Taking("""{"type":"object","a":1}"""),
            Taking("""{"type":"object","a":1,"a":1}"""));
        yield return Change("SpaceInsideAText", Taking("""{"type":"object","title":"a b"}"""),
            Taking("""{"type":"object","title":"a  b"}"""));

        foreach (TestCaseData hint in HintChanges()) yield return hint;
    }

    /// <summary>For each of the four hints, unsaid against false, and false against true.</summary>
    private static IEnumerable<TestCaseData> HintChanges()
    {
        (string Name, Func<bool?, ToolAnnotations> Saying)[] hints =
        [
            ("OnlyReads", said => new ToolAnnotations { ReadOnlyHint = said }),
            ("Destroys", said => new ToolAnnotations { DestructiveHint = said }),
            ("SameWhenRepeated", said => new ToolAnnotations { IdempotentHint = said }),
            ("ReachesOutside", said => new ToolAnnotations { OpenWorldHint = said }),
        ];
        foreach ((string name, Func<bool?, ToolAnnotations> saying) in hints)
        {
            yield return Change($"{name}_FromUnsaidToFalse", Told("Look"), Told("Look", hints: saying(false)));
            yield return Change($"{name}_FromFalseToTrue", Hinted(saying(false)), Hinted(saying(true)));
        }

        yield return Change("AHintThatMovesToTheNext", Hinted(new ToolAnnotations { IdempotentHint = true }),
            Hinted(new ToolAnnotations { OpenWorldHint = true }));
    }

    /// <summary>One change, under a name of its own.</summary>
    private static TestCaseData Change(string name, Tool before, Tool after) =>
        new TestCaseData(before, after).SetName($"AChange_{name}");

    /// <summary>The hash of one tool, the only one named.</summary>
    private static string HashOf(Tool tool) => ServerToolsHash.Of([tool], Look).Value;

    /// <summary>The tool with this title, description and hints.</summary>
    private static Tool Told(string? title, string? description = null, ToolAnnotations? hints = null) => new()
    {
        Name = "look",
        Title = title,
        Description = description,
        Annotations = hints,
    };

    /// <summary>The tool with these hints and no words.</summary>
    private static Tool Hinted(ToolAnnotations hints) => Told(null, hints: hints);

    /// <summary>The tool with this schema of its arguments.</summary>
    private static Tool Taking(string schema) => new()
    {
        Name = "look",
        InputSchema = Json(schema),
    };

    /// <summary>The tool with this schema of its answer, and a title.</summary>
    private static Tool Giving(string schema) => new()
    {
        Name = "look",
        Title = "Look",
        OutputSchema = Json(schema),
    };

    /// <summary>A text as the JSON it holds, spaced and escaped as it was written.</summary>
    private static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);
}
