using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Mcp.Tools;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Tools;

/// <summary>
/// A server's word about a tool counts for one thing: a trusted server's tool that says it only reads, and doesn't say
/// it destroys, is a read. Every other tool carries no effect at all.
/// </summary>
public class ServerToolEffectTests
{
    /// <summary>What a trusted read is: read-only, not destructive, repeatable, and reaching outside.</summary>
    private static readonly ToolEffect Read = new(ReadOnly: true, Destructive: false, Idempotent: true,
        OpenWorld: true);

    /// <summary>
    /// A trusted tool that says it only reads is a read, also when it says nothing of destroying: MCP gives that hint a
    /// meaning only for a tool that isn't a read.
    /// </summary>
    [TestCase(null)]
    [TestCase(false)]
    public void ATrustedRead_IsARead(bool? destroys)
    {
        var hints = new ToolAnnotations
        {
            ReadOnlyHint = true,
            DestructiveHint = destroys
        };

        Assert.That(ServerToolEffect.Of(Look(hints), trusted: true), Is.EqualTo(Read));
    }

    /// <summary>What a trusted read says of repeating it and of reaching outside changes nothing.</summary>
    [Test]
    public void ItsOtherTwoHints_ChangeNothing()
    {
        var hints = new ToolAnnotations
        {
            ReadOnlyHint = true,
            IdempotentHint = false,
            OpenWorldHint = false
        };

        Assert.That(ServerToolEffect.Of(Look(hints), trusted: true), Is.EqualTo(Read));
    }

    /// <summary>Any other tool of a trusted server carries nothing, one that says it destroys nothing too.</summary>
    [TestCase(true, true, TestName = "ReadsAndDestroys_CarriesNothing")]
    [TestCase(null, false, TestName = "DestroysNothing_CarriesNothing")]
    [TestCase(false, false, TestName = "ActsAndDestroysNothing_CarriesNothing")]
    [TestCase(false, null, TestName = "Acts_CarriesNothing")]
    [TestCase(null, null, TestName = "SaysNothing_CarriesNothing")]
    public void AnyOtherTool(bool? reads, bool? destroys)
    {
        var hints = new ToolAnnotations
        {
            ReadOnlyHint = reads,
            DestructiveHint = destroys
        };

        Assert.That(ServerToolEffect.Of(Look(hints), trusted: true), Is.Null);
    }

    /// <summary>A tool with no hints at all carries nothing.</summary>
    [Test]
    public void AToolWithNoHints_CarriesNothing() =>
        Assert.That(ServerToolEffect.Of(Look(hints: null), trusted: true), Is.Null);

    /// <summary>Nothing an untrusted server says counts.</summary>
    [Test]
    public void AnUntrustedRead_CarriesNothing()
    {
        var hints = new ToolAnnotations
        {
            ReadOnlyHint = true,
            DestructiveHint = false
        };

        Assert.That(ServerToolEffect.Of(Look(hints), trusted: false), Is.Null);
    }

    /// <summary>
    /// A server's read tool is a read when the settings trust the server, and carries nothing otherwise.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void ALinkReader_IsARead_OnlyFromATrustedServer(bool trusted) =>
        Assert.That(ServerToolEffect.OfReader(trusted), Is.EqualTo(trusted ? Read : null));

    /// <summary>A tool with these hints.</summary>
    private static Tool Look(ToolAnnotations? hints) => new()
    {
        Name = "look",
        Annotations = hints
    };
}
