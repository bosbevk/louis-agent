using System.Text.Json;
using LouisAgent.Abstractions.Logging.Content;
using LouisAgent.Core.Logging;

namespace LouisAgent.Core.Tests.Logging.Content;

/// <summary>
/// What a log line shows of a value. By default it's a keyed hash and the length, so the same value matches itself in
/// one process, but nobody can undo a hash by hashing a list of towns (the key is random per process and never written
/// down). The mode is process-wide, so these run one at a time and put it back to the default.
/// </summary>
[NonParallelizable]
public class LogContentTests
{
    private static readonly Dictionary<string, object?> Args = new()
    {
        ["area"] = "Malmesbury",
        ["limit"] = 5,
        ["near"] = new
        {
            lat = -33.46,
            lon = 18.73
        },
        ["note"] = null
    };

    /// <summary>
    /// Puts the logging back to its default after each test, so the next one starts clean.
    /// </summary>
    [TearDown]
    public void TearDown() => AgentLogging.Configure(null);

    /// <summary>The arguments as a log line shows them when the tool declares every name they carry.</summary>
    private static string Logged(IDictionary<string, object?>? arguments) =>
        LogContent.OfArguments(arguments, arguments?.Keys.ToList() ?? []);

    /// <summary>
    /// A name the tool doesn't declare is the model's own words, an email address as easily as a key, so it is
    /// counted and hashed with its value, never written.
    /// </summary>
    [Test]
    public void Hashed_AnUndeclaredName_IsCountedAndHashed_NeverWritten()
    {
        AgentLogging.Configure(null, LogContentMode.Hashed);
        var arguments = new Dictionary<string, object?> { ["area"] = "Malmesbury", ["louis@example.com"] = "hi" };

        string text = LogContent.OfArguments(arguments, ["area"]);

        Assert.That(text, Does.Not.Contain("louis@example.com"));
        Assert.That(text, Does.Match(@"^area=#[0-9a-f]{12} \(10\), undeclared\(1\)=#[0-9a-f]{12} \(\d+\)$"));
    }

    /// <summary>
    /// Two different sets of stray names hash apart, even when their names and values joined with line breaks would
    /// read the same.
    /// </summary>
    [Test]
    public void Hashed_TwoDifferentSetsOfUndeclaredNames_HashApart()
    {
        AgentLogging.Configure(null, LogContentMode.Hashed);
        var one = new Dictionary<string, object?> { ["a"] = "b\nc=d", ["e"] = "f" };
        var other = new Dictionary<string, object?> { ["a"] = "b", ["c"] = "d\ne=f" };

        Assert.That(LogContent.OfArguments(one, []), Is.Not.EqualTo(LogContent.OfArguments(other, [])));
    }

    /// <summary>
    /// When the serializer refuses the arguments, what is written in their place is still one line of escaped JSON:
    /// no line break or bare angle bracket from the model's own text reaches a log or a summary's request.
    /// </summary>
    [Test]
    public void Full_ArgumentsTheSerializerRefuses_AreStillOneLineOfEscapedJson()
    {
        AgentLogging.Configure(null, LogContentMode.Full);
        using var document = JsonDocument.Parse("{\"q\":\"\\uD800\",\"note\":[1,\n\"[ERROR] forged <outside-text\"]}");
        var arguments = document.RootElement.EnumerateObject()
            .ToDictionary(p => p.Name, p => (object?)p.Value.Clone());

        string text = Logged(arguments);

        Assert.That(text, Does.Not.Contain("\n").And.Not.Contain("<"));
        Assert.That(() => JsonDocument.Parse(text).Dispose(), Throws.Nothing, "still JSON");
    }

    /// <summary>
    /// A name .NET can't write as JSON, a lone surrogate, never makes the line throw, in either mode.
    /// </summary>
    [TestCase(LogContentMode.Hashed)]
    [TestCase(LogContentMode.Full)]
    public void AnUnwritableName_NeverThrows(LogContentMode mode)
    {
        AgentLogging.Configure(null, mode);
        var arguments = new Dictionary<string, object?> { ["\uD800"] = 1 };

        Assert.That(() => Logged(arguments), Throws.Nothing);
        Assert.That(() => LogContent.JsonOf(arguments), Throws.Nothing);
    }

    /// <summary>The same stray names and values hash alike whatever order the model sent them in.</summary>
    [Test]
    public void Hashed_TheUndeclaredNames_HashAlikeInAnyOrder()
    {
        AgentLogging.Configure(null, LogContentMode.Hashed);
        var one = new Dictionary<string, object?> { ["b"] = "2", ["a"] = "1" };
        var other = new Dictionary<string, object?> { ["a"] = "1", ["b"] = "2" };

        Assert.That(LogContent.OfArguments(one, []), Is.EqualTo(LogContent.OfArguments(other, [])));
        Assert.That(LogContent.OfArguments(one, []), Does.StartWith("undeclared(2)=#"));
    }

    /// <summary>
    /// However many arguments or however long a value, the line stops at its bound and ends with the cut's mark, in
    /// both modes.
    /// </summary>
    [TestCase(LogContentMode.Hashed)]
    [TestCase(LogContentMode.Full)]
    public void TheLine_IsBounded_AndMarkedWhereItIsCut(LogContentMode mode)
    {
        AgentLogging.Configure(null, mode);
        var arguments = Enumerable.Range(0, 500)
            .ToDictionary(i => $"a{i}", object? (_) => new string('x', 100));

        string text = Logged(arguments);

        Assert.That(text, Has.Length.EqualTo(LogContent.ArgumentsShown + "...".Length));
        Assert.That(text, Does.EndWith("..."));
    }

    /// <summary>
    /// A model can send what .NET can't turn back into text, an escaped lone surrogate, or arrays nested as deep as a
    /// serializer goes. The line still writes: hashed by the JSON the model sent, or in full as JSON that holds it.
    /// </summary>
    [TestCase(LogContentMode.Hashed, "q=#", "deep=#")]
    [TestCase(LogContentMode.Full, "\"q\":\"", "\"deep\":[[[")]
    public void AValueNoSerializerWrites_StillLogs(LogContentMode mode, string question, string nested)
    {
        AgentLogging.Configure(null, mode);
        string deep = $"{new string('[', 63)}{new string(']', 63)}";
        using var document = JsonDocument.Parse($$"""{"q":"\uD800","deep":{{deep}}}""");
        var arguments = document.RootElement.EnumerateObject()
            .ToDictionary(p => p.Name, p => (object?)p.Value.Clone());

        string text = "";
        Assert.That(() => text = Logged(arguments), Throws.Nothing);
        Assert.That(text, Does.Contain(question).And.Contain(nested));
    }

    /// <summary>
    /// The same value hashes the same twice in one process, and a different key gives a different hash.
    /// </summary>
    [Test]
    public void OneValue_HashesTheSameTwiceInAProcess_AndAnotherKeyHashesItDifferently()
    {
        AgentLogging.Configure(null, LogContentMode.Hashed);

        string first = LogContent.Of("Malmesbury"), second = LogContent.Of("Malmesbury");
        Assert.That(second, Is.EqualTo(first));
        Assert.That(LogContent.Of("Malmesbury"), Is.Not.EqualTo(LogContent.Of("Paarl")));
        byte[] one = new byte[32], other = [.. Enumerable.Repeat((byte)7, 32)];
        Assert.That(LogContent.Hash("Malmesbury", one), Is.Not.EqualTo(LogContent.Hash("Malmesbury", other)),
            "a plain SHA-256 would be the same everywhere");
    }

    /// <summary>
    /// A hashed value reads as "#" with twelve hex digits and its length; a missing one just says null.
    /// </summary>
    [Test]
    public void TheShape_IsHashTwelveHexDigitsAndTheLength_AndNullIsNull()
    {
        AgentLogging.Configure(null, LogContentMode.Hashed);

        Assert.That(LogContent.Of("Malmesbury"), Does.Match(@"^#[0-9a-f]{12} \(10\)$"));
        Assert.That(LogContent.Of(""), Does.Match(@"^#[0-9a-f]{12} \(0\)$"));
        Assert.That(LogContent.Of(null), Is.EqualTo("null"));
        Assert.That(LogContent.Of("Malmesbury", cut: 3), Does.Match(@"^#[0-9a-f]{12} \(10\)$"),
            "the cut is for the full text; the hash is of the whole value");
    }

    /// <summary>
    /// The log never holds a plain SHA-256, which anyone could look up.
    /// </summary>
    [Test]
    public void ThePlainSha256_IsNotWhatItWrites()
    {
        AgentLogging.Configure(null, LogContentMode.Hashed);
        string plain = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("Malmesbury"u8))[..12];

        Assert.That(LogContent.Of("Malmesbury"), Does.Not.Contain(plain));
    }

    /// <summary>
    /// In full mode you see the value itself, cut short with three dots where the caller asks.
    /// </summary>
    [Test]
    public void Full_ReturnsTheValue_CutWithThreeDotsWhereAsked()
    {
        AgentLogging.Configure(null, LogContentMode.Full);

        Assert.That(LogContent.Of("Malmesbury"), Is.EqualTo("Malmesbury"));
        Assert.That(LogContent.Of("Malmesbury", cut: 10), Is.EqualTo("Malmesbury"));
        Assert.That(LogContent.Of("Malmesbury", cut: 4), Is.EqualTo("Malm..."));
        Assert.That(LogContent.Of(null), Is.EqualTo("null"));
    }

    /// <summary>
    /// In full mode a tool's arguments log exactly as the JSON they always did.
    /// </summary>
    [Test]
    public void Full_Arguments_AreByteEqualToTheJsonOfToday()
    {
        AgentLogging.Configure(null, LogContentMode.Full);

        Assert.That(Logged(Args), Is.EqualTo(JsonSerializer.Serialize(Args)));
        Assert.That(Logged(new Dictionary<string, object?> { ["to"] = "Louis" }),
            Is.EqualTo("{\"to\":\"Louis\"}"));
        Assert.That(Logged(null), Is.EqualTo("null"));
    }

    /// <summary>
    /// Hashed arguments keep their names in order, so you can see what was passed, but never a value.
    /// </summary>
    [Test]
    public void Hashed_Arguments_KeepTheNamesInOrder_AndShowNoValue()
    {
        AgentLogging.Configure(null, LogContentMode.Hashed);

        string text = Logged(Args);

        Assert.That(text,
            Does.Match(
                @"^area=#[0-9a-f]{12} \(10\), limit=#[0-9a-f]{12} \(1\), near=#[0-9a-f]{12} \(\d+\), note=null$"));
        Assert.That(text, Does.Not.Contain("Malmesbury").And.Not.Contain("33.46").And.Not.Contain("18.73"));
        Assert.That(Logged(new Dictionary<string, object?>()), Is.EqualTo("{}"));
        Assert.That(Logged(null), Is.EqualTo("null"));
    }

    /// <summary>
    /// A text argument hashes as the text itself; a number or an object hashes as its JSON.
    /// </summary>
    [Test]
    public void Hashed_Arguments_HashAStringAsItsText_AndAnythingElseAsItsJson()
    {
        AgentLogging.Configure(null, LogContentMode.Hashed);

        string text = Logged(new Dictionary<string, object?>
        {
            ["area"] = "Malmesbury",
            ["limit"] = 5,
            // An argument the model sends may be any object at all, so an anonymous one stands for it here.
            ["near"] = new { lat = 1 }
        });

        Assert.That(text,
            Does.Contain($"area={LogContent.Of("Malmesbury")}").And.Contain($"limit={LogContent.Of("5")}").And
                .Contain($"near={LogContent.Of("{\"lat\":1}")}"));
    }

    /// <summary>
    /// The model's arguments arrive as JSON, and a town in them hashes the same as that town logged by the shops, so
    /// you can follow one through the log.
    /// </summary>
    [Test]
    public void Hashed_Arguments_FromTheModel_AreJsonElements_AndAStringHashesAsItsText()
    {
        // The model's arguments arrive as JsonElement, not string. Hashed as JSON, "Malmesbury" would keep its quotes
        // (length 12) and hash differently from the same town logged by the shops as a plain string, giving one town
        // two hashes in one log. So a string element hashes as its text, and the tool call and the shop's lines can
        // be followed.
        AgentLogging.Configure(null, LogContentMode.Hashed);
        const string sent = """{"area":"Malmesbury","q":"café","limit":5,"near":{"lat":1},"on":true,"none":null}""";
        using var document = JsonDocument.Parse(sent);
        var arguments = document.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone());

        string text = Logged(arguments);

        Assert.That(text, Does.Contain($"area={LogContent.Of("Malmesbury")}").And.Contain("(10)"));
        Assert.That(text, Does.Contain($"q={LogContent.Of("café")}"),
            "the text, unescaped, not the serializer's \\u00e9");
        Assert.That(text,
            Does.Contain($"limit={LogContent.Of("5")}").And.Contain($"near={LogContent.Of("{\"lat\":1}")}").And
                .Contain($"on={LogContent.Of("true")}"),
            "anything else hashes as its JSON, as before");
        Assert.That(text, Does.Contain("none=null"), "a JSON null logs as null, as a missing argument does");
    }

    /// <summary>
    /// "Malmesbury" as JSON and "Malmesbury" as plain text log as the same hash.
    /// </summary>
    [Test]
    public void Hashed_Arguments_AJsonStringAndAPlainStringOfTheSameText_HashAlike()
    {
        AgentLogging.Configure(null, LogContentMode.Hashed);
        using var document = JsonDocument.Parse("\"Malmesbury\"");

        Assert.That(Logged(new Dictionary<string, object?> { ["area"] = document.RootElement.Clone() }),
            Is.EqualTo(Logged(new Dictionary<string, object?> { ["area"] = "Malmesbury" })));
    }

    /// <summary>
    /// Setting the logging up a second time keeps the key, so a value hashes the same before and after.
    /// </summary>
    [Test]
    public void TheKey_SurvivesAnotherConfigure_SoLinesBeforeAndAfterHashAlike()
    {
        // AgentHost configures twice; a value logged between them must still match.
        AgentLogging.Configure(null, LogContentMode.Hashed);
        string before = LogContent.Of("Malmesbury");
        AgentLogging.Configure(null, LogContentMode.Hashed);

        Assert.That(LogContent.Of("Malmesbury"), Is.EqualTo(before));
    }
}
