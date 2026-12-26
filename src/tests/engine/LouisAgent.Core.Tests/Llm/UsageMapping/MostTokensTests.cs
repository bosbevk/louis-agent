using System.Text;
using System.Text.Json;
using LouisAgent.Core.Llm.Providers;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Llm.UsageMapping;

/// <summary>
/// The most tokens a request can have used: the prompt as the provider counted it, or no more than its bytes, and the
/// whole reply it was allowed.
/// </summary>
public class MostTokensTests
{
    /// <summary>One short question.</summary>
    private static readonly ChatMessage[] Question = [new(ChatRole.User, "hi")];

    /// <summary>The reply counts at the longest the request allowed.</summary>
    [Test]
    public void TheReply_CountsAtTheLongestTheRequestAllowed()
    {
        var options = new ChatOptions { MaxOutputTokens = 1_234 };

        Assert.That(MostTokens.Of(Question, options, prompt: null).Output, Is.EqualTo(1_234));
    }

    /// <summary>A request that sets no limit has the one every provider's client is built with.</summary>
    [Test]
    public void ARequestWithNoLimit_HasTheProvidersOwn()
    {
        Assert.That(MostTokens.Of(Question, options: null, prompt: null).Output, Is.EqualTo(LlmLimits.MaxOutputTokens));
    }

    /// <summary>A prompt the provider counted keeps those counts, kind by kind.</summary>
    [Test]
    public void ACountedPrompt_KeepsItsCounts()
    {
        var counted = new UsageTokens(10, 248, 5_000, null, null, CacheWrite1h: 100);
        var options = new ChatOptions { MaxOutputTokens = 900 };

        Assert.That(MostTokens.Of(Question, options, counted), Is.EqualTo(counted with { Output = 900 }));
    }

    /// <summary>
    /// A prompt nobody counted is at least every byte of what was sent, a token being one byte or more: the messages,
    /// a call and its result, the instructions and the tools. Which part was cached stays unsaid.
    /// </summary>
    [Test]
    public void AnUncountedPrompt_IsAtLeastEveryByteSent()
    {
        const string words = "Môre, wat kos dit? 你好";
        const string schema = """{"type":"object","properties":{"path":{"type":"string"}}}""";
        var call = new FunctionCallContent("c1", "ReadPage", new Dictionary<string, object?> { ["path"] = words });
        ChatMessage[] messages =
        [
            new(ChatRole.System, words), new(ChatRole.User, words), new(ChatRole.Assistant, [call]),
            new(ChatRole.Tool, [new FunctionResultContent("c1", words)]),
        ];
        var tool = AIFunctionFactory.CreateDeclaration("ReadPage", words, JsonDocument.Parse(schema).RootElement);
        var options = new ChatOptions
        {
            Instructions = words,
            Tools = [tool],
        };

        var most = MostTokens.Of(messages, options, prompt: null);

        int sent = 6 * Encoding.UTF8.GetByteCount(words) + Encoding.UTF8.GetByteCount(schema);
        Assert.Multiple(() =>
        {
            Assert.That(most.Input, Is.GreaterThanOrEqualTo(sent));
            Assert.That(most.Input, Is.LessThan(sent + 804 + 600), "the bytes sent, not a guess far above them");
            Assert.That((most.CacheRead, most.CacheWrite), Is.EqualTo(((long?)null, (long?)null)));
        });
    }

    /// <summary>Half a character pair, which a JSON text can hold and the serializer refuses to write.</summary>
    private static readonly JsonElement HalfAPair =
        JsonDocument.Parse($"\"{new string('a', 500)}\\ud83d\"").RootElement;

    /// <summary>What a tool can hand back that can't be written as JSON, each with 500 characters of its own.</summary>
    private static readonly TestCaseData[] CantBeWritten =
    [
        new TestCaseData(HalfAPair).SetArgDisplayNames("half a character pair"),
        new TestCaseData(new Unwritable(new string('b', 500))).SetArgDisplayNames("an object that refuses"),
    ];

    /// <summary>
    /// A piece that can't be written as JSON is counted by its own text, and all the rest as it was sent, so the bound
    /// still covers the whole prompt.
    /// </summary>
    [TestCaseSource(nameof(CantBeWritten))]
    public void AResultThatCantBeWritten_IsCountedByItsText_BesideAllTheRest(object result)
    {
        string words = new('w', 2_000);
        ChatMessage[] messages =
        [
            new(ChatRole.User, words), new(ChatRole.Tool, [new FunctionResultContent("c1", result)]),
        ];

        Assert.That(InputOf(messages), Is.InRange(2_500, 3_500));
    }

    /// <summary>
    /// A call whose argument can't be written is counted the same way, its name and its other values too.
    /// </summary>
    [TestCaseSource(nameof(CantBeWritten))]
    public void AnArgumentThatCantBeWritten_IsCountedByItsText_BesideTheOthers(object argument)
    {
        var arguments = new Dictionary<string, object?>
        {
            ["odd"] = argument,
            ["path"] = new string('p', 2_000),
        };
        ChatMessage[] messages = [new(ChatRole.Assistant, [new FunctionCallContent("c1", "ReadPage", arguments)])];

        Assert.That(InputOf(messages), Is.InRange(2_508, 3_500));
    }

    /// <summary>An object that can't even say its own text still leaves the rest of the prompt counted.</summary>
    [Test]
    public void AnObjectWithNoTextEither_LeavesTheRestCounted()
    {
        ChatMessage[] messages =
        [
            new(ChatRole.User, new string('w', 2_000)),
            new(ChatRole.Tool, [new FunctionResultContent("c1", new Unwritable(text: null))]),
        ];

        Assert.That(InputOf(messages), Is.InRange(2_000, 3_000));
    }

    /// <summary>Pieces that are no call and no result, each about 2,000 bytes.</summary>
    private static readonly TestCaseData[] OtherPieces =
    [
        new TestCaseData(new TextContent(new string('t', 2_000))).SetArgDisplayNames("words"),
        new TestCaseData(new TextReasoningContent("so") { ProtectedData = new string('s', 2_000) })
            .SetArgDisplayNames("saved thinking"),
        new TestCaseData(new DataContent(new byte[1_500], "text/plain")).SetArgDisplayNames("a text file"),
    ];

    /// <summary>A piece carrying something beside it that can't be written still counts its own bytes.</summary>
    [TestCaseSource(nameof(OtherPieces))]
    public void APieceWithSomethingUnwritableBesideIt_StillCountsItsOwn(AIContent piece)
    {
        piece.AdditionalProperties = new AdditionalPropertiesDictionary { ["odd"] = new Unwritable("odd") };

        Assert.That(InputOf([new ChatMessage(ChatRole.User, [piece])]), Is.InRange(2_000, 2_500));
    }

    /// <summary>A PDF of a few bytes, which may hold any number of pages.</summary>
    private static DataContent Pdf => new(new byte[300], "application/pdf");

    /// <summary>Pieces a model reads more of than their bytes say, straight in a message or handed back by a tool.</summary>
    private static readonly TestCaseData[] WithNoBoundOfTheirOwn =
    [
        new TestCaseData(Pdf).SetArgDisplayNames("a PDF"),
        new TestCaseData(new UriContent("https://example.com/a.pdf", "application/pdf"))
            .SetArgDisplayNames("a file by its address"),
        new TestCaseData(new HostedFileContent("file_1")).SetArgDisplayNames("a file by its id"),
        new TestCaseData(new FunctionResultContent("c1", Pdf)).SetArgDisplayNames("a PDF from a tool"),
        new TestCaseData(new FunctionResultContent("c1", new AIContent[] { new TextContent("here"), Pdf }))
            .SetArgDisplayNames("a PDF among what a tool gave"),
    ];

    /// <summary>
    /// A prompt holding a piece its bytes can't bound counts as the largest a model takes, once however many it holds,
    /// and never as less than the bytes of the rest.
    /// </summary>
    [TestCaseSource(nameof(WithNoBoundOfTheirOwn))]
    public void APieceItsBytesCantBound_MakesThePromptTheLargestThereIs(AIContent piece)
    {
        ChatMessage[] twice = [new(ChatRole.User, "Read these."), new(ChatRole.User, [piece, piece])];
        ChatMessage[] besideMore = [new(ChatRole.User, new string('w', 1_200_000)), new(ChatRole.User, [piece])];

        Assert.Multiple(() =>
        {
            Assert.That(InputOf(twice), Is.EqualTo(1_000_000));
            Assert.That(InputOf(besideMore), Is.InRange(1_200_000, 1_201_000));
        });
    }

    /// <summary>A picture of a few bytes, which may be of any size once it is drawn.</summary>
    private static DataContent Picture => new(new byte[300], "image/png");

    /// <summary>One picture, however it is sent.</summary>
    private static readonly TestCaseData[] Pictures =
    [
        new TestCaseData(Picture).SetArgDisplayNames("its bytes"),
        new TestCaseData(new UriContent("https://example.com/a.png", "image/png")).SetArgDisplayNames("its address"),
        new TestCaseData(new HostedFileContent("file_1") { MediaType = "image/png" }).SetArgDisplayNames("its id"),
        new TestCaseData(new FunctionResultContent("c1", Picture)).SetArgDisplayNames("a tool's result"),
    ];

    /// <summary>
    /// A picture counts at the most a model makes of one, since it is read by its size when drawn and not by its bytes.
    /// </summary>
    [TestCaseSource(nameof(Pictures))]
    public void APicture_CountsAtTheMostAModelMakesOfOne(AIContent picture)
    {
        Assert.That(InputOf([new ChatMessage(ChatRole.User, [picture, picture])]), Is.InRange(2 * 4_784, 2 * 5_500));
    }

    /// <summary>A request with tools has the provider's own words about using them, once, however many it has.</summary>
    [Test]
    public void ARequestWithTools_AddsTheProvidersOwnWordsAboutThem_Once()
    {
        var schema = JsonDocument.Parse("{}").RootElement;
        var options = new ChatOptions
        {
            Tools =
            [
                AIFunctionFactory.CreateDeclaration("A", "", schema),
                AIFunctionFactory.CreateDeclaration("B", "", schema),
            ],
        };

        long? without = MostTokens.Of(Question, options: null, prompt: null).Input;
        long? with = MostTokens.Of(Question, options, prompt: null).Input;

        Assert.That(with - without, Is.InRange(804, 804 + 20));
    }

    /// <summary>The prompt's bound, or 0 with the failure written down when working it out threw.</summary>
    private static long InputOf(ChatMessage[] messages)
    {
        try
        {
            return MostTokens.Of(messages, options: null, prompt: null).Input ?? 0;
        }
        catch (Exception ex)
        {
            TestContext.Out.WriteLine($"The bound threw {ex.GetType().Name}: {ex.Message}");
            return 0;
        }
    }

    /// <summary>An object whose property throws when it is read, so no serializer can write it.</summary>
    private sealed class Unwritable(string? text)
    {
        /// <summary>Always refuses.</summary>
        public string Value => throw new InvalidOperationException("no value");

        /// <summary>Its text, or a refusal when it has none.</summary>
        public override string ToString() => text ?? throw new InvalidOperationException("no text");
    }
}
