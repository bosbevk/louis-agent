using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records.Arguments;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Agent.Audit.Arguments.AuditedCall;

namespace LouisAgent.Core.Tests.Agent.Audit.Arguments;

/// <summary>
/// A call's arguments on its line in an operator's turn: a marked text or flag kept, every other value only as its
/// keyed hash, and a key the tool doesn't declare never named.
/// </summary>
public class AuditArgumentsTests
{
    private static readonly AuditHashKey Key = AuditHashKey.Process;

    /// <summary>A marked branch and flag are kept; the text, the quiet flag and the count are hashed.</summary>
    [Test]
    public async Task AMarkedValue_IsKept_AndEveryOtherIsHashed()
    {
        var line = await LineOf(From("""{"branch":"main","force":true,"text":"hello","quiet":false,"count":3}"""),
            Key, Defaults);

        Assert.Multiple(() =>
        {
            Assert.That(line.HashKeyId, Is.EqualTo(Key.Id));
            Assert.That(line.Undeclared, Is.Null);
            Assert.That(line.Arguments,
                Is.EqualTo(new[]
                {
                    new AuditArgument("branch", AuditValueKind.Text, Value: "main"),
                    new AuditArgument("force", AuditValueKind.Boolean, Value: "true"),
                    new AuditArgument("text", AuditValueKind.Text, Hash: Key.Hash("hello"u8), Bytes: 5),
                    new AuditArgument("quiet", AuditValueKind.Boolean, Hash: Key.Hash("false"u8)),
                    new AuditArgument("count", AuditValueKind.Number, Hash: Key.Hash("3"u8), Bytes: 1)
                }));
        });
    }

    /// <summary>A marked choice, as a parameter and as a draft's field, is kept as its name.</summary>
    [Test]
    public async Task AMarkedChoice_IsKeptAsItsName()
    {
        var line = await LineOf(From("""{"kind":"Urgent","draft":{"title":"t","body":"b","kind":"Urgent"}}"""),
            Key, Defaults);

        Assert.That(line.Arguments, Does.Contain(new AuditArgument("kind", AuditValueKind.Text, Value: "Urgent"))
            .And.Contain(new AuditArgument("draft.kind", AuditValueKind.Text, Value: "Urgent")));
    }

    /// <summary>Two escapings of one text, and two layouts of one object, hash alike.</summary>
    [Test]
    public async Task OneValueWrittenTwoWays_HashesAlike()
    {
        var plain = await LineOf(From("""{"text":"é","payload":{"a":1,"b":"é<"}}"""), Key, Defaults);
        var escaped = await LineOf(From("""{"text":"é","payload":{ "a" : 1, "b":"é<" }}"""), Key,
            Defaults);

        Assert.That(escaped.Arguments, Is.EqualTo(plain.Arguments));
    }

    /// <summary>A marked text that holds a URL is hashed whole, with no part of what it carries on the line.</summary>
    [TestCase("https://ghp_tok3nvalue@github.com/owner/repo")]
    [TestCase("https://x-access-token:tok3nvalue@github.com/owner/repo")]
    [TestCase("ssh://git@host/path?token=tok3nvalue")]
    public async Task AMarkedTextHoldingAUrl_IsHashedWhole(string url)
    {
        var line = await LineOf(From($$"""{"branch":"{{url}}"}"""), Key, Defaults);

        Assert.Multiple(() =>
        {
            Assert.That(line.Arguments.Single().Value, Is.Null);
            Assert.That(line.Arguments.Single().Hash, Has.Length.EqualTo(64));
            Assert.That(TextOf(line), Does.Not.Contain("tok3n"));
        });
    }

    /// <summary>Names a git ref carries stay readable.</summary>
    [TestCase("origin")]
    [TestCase("stash@{0}")]
    public async Task AMarkedRefName_StaysReadable(string name)
    {
        var line = await LineOf(From($$"""{"branch":"{{name}}"}"""), Key, Defaults);

        Assert.That(line.Arguments.Single(), Is.EqualTo(new AuditArgument("branch", AuditValueKind.Text, Value: name)));
    }

    /// <summary>A marked text over the host's limit is cut on a whole character, beside the whole one's hash.</summary>
    [Test]
    public async Task ALongMarkedText_IsCutOnAWholeCharacter()
    {
        const string text = "abcdefghi😀z";
        var limits = new HostLimits { AuditReadableCharacters = 10 };

        var line = await LineOf(From($$"""{"branch":"{{text}}"}"""), Key, limits);

        Assert.That(line.Arguments.Single(), Is.EqualTo(new AuditArgument("branch", AuditValueKind.Text,
            Value: "abcdefghi", Hash: Key.Hash("abcdefghi😀z"u8), Bytes: 14)));
    }

    /// <summary>A key the tool doesn't declare leaves no part of its name on the line, in either turn.</summary>
    [Test]
    public async Task AnUndeclaredKey_LeavesNoPartOfItsName([Values] bool visitor)
    {
        string name = "jane.doe@example.com 082 555 1234".PadRight(10_000, 'x');
        var arguments = new AIFunctionArguments { [name] = "a value" };

        var line = await LineOf(arguments, Key, Defaults, visitor ? Visitor : null);

        Assert.Multiple(() =>
        {
            Assert.That(line.Undeclared?.Count, Is.EqualTo(1));
            // Each part holds a letter or a space no hex id or hash can, so none can turn up on the line by chance.
            Assert.That(TextOf(line), Does.Not.Contain("jane").And.Not.Contain("082 555").And.Not.Contain("xxxx"));
        });
    }

    /// <summary>One stray key and a thousand give lines of one length, but for the digits of their counts.</summary>
    [Test]
    public async Task OneStrayKeyOrAThousand_GiveLinesOfOneLength_ButForTheirCounts()
    {
        var one = await LineOf(Strays(1), Key, Defaults);
        // At one time and one operation, since the time's written length moves with its fraction of a second.
        var many = await LineOf(Strays(1_000), Key, Defaults) with { At = one.At, Operation = one.Operation };

        int digits = Digits(many.Undeclared!.Count) - Digits(one.Undeclared!.Count)
            + Digits(many.Undeclared.Bytes) - Digits(one.Undeclared.Bytes);
        Assert.That(TextOf(many), Has.Length.EqualTo(TextOf(one).Length + digits));
    }

    /// <summary>The same stray names, in any order, share their names' hash; other values change the hash.</summary>
    [Test]
    public async Task TheSameStrayNames_ShareTheirNamesHash_AndOtherValuesDiffer()
    {
        var first = await LineOf(From("""{"zeta":1,"alpha":2}"""), Key, Defaults);
        var second = await LineOf(From("""{"alpha":3,"zeta":4}"""), Key, Defaults);

        Assert.Multiple(() =>
        {
            Assert.That(second.Undeclared!.NamesHash, Is.EqualTo(first.Undeclared!.NamesHash));
            Assert.That(second.Undeclared.Hash, Is.Not.EqualTo(first.Undeclared.Hash));
        });
    }

    /// <summary>A top-level key in other capitals isn't the one the tool declares, so it is a stray.</summary>
    [Test]
    public async Task AKeyInOtherCapitals_IsUndeclared()
    {
        var line = await LineOf(From("""{"Branch":"main"}"""), Key, Defaults);

        Assert.Multiple(() =>
        {
            Assert.That(line.Arguments, Is.Empty);
            Assert.That(line.Undeclared?.Count, Is.EqualTo(1));
            Assert.That(TextOf(line), Does.Not.Contain("main"));
        });
    }

    /// <summary>A value with no bytes of its own is unreadable, hashed as the label, with no byte count.</summary>
    [Test]
    public async Task AValueWithNoBytes_IsUnreadable_HashedAsTheLabel([Values] bool aDelegate)
    {
        object payload = aDelegate ? new Action(() => { }) : default(System.Text.Json.JsonElement);

        var line = await LineOf(new AIFunctionArguments { ["payload"] = payload }, Key, Defaults);

        Assert.That(line.Arguments.Single(),
            Is.EqualTo(new AuditArgument("payload", AuditValueKind.Unreadable, Hash: Key.Hash(NoBytesLabel))));
    }

    /// <summary>Arguments made of numbered stray keys.</summary>
    private static AIFunctionArguments Strays(int count)
    {
        var arguments = new AIFunctionArguments();
        for (int number = 0; number < count; number++)
            arguments[$"stray{number}"] = 1;
        return arguments;
    }

    /// <summary>How many digits a count is written with.</summary>
    private static int Digits(long count) => count.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
}
