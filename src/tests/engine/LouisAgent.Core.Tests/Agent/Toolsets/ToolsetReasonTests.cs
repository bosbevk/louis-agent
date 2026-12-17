using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Web;

namespace LouisAgent.Core.Tests.Agent.Toolsets;

/// <summary>
/// A toolset can say why it is off beyond the settings it lacks: a required one that is off is refused in its own
/// words, an optional one is left out and the log says why, and one whose reason isn't off still loads. Each answer
/// reads the reason once.
/// </summary>
/// <remarks>Not run beside other tests: the log is read from the console, which every test shares.</remarks>
[NonParallelizable]
public class ToolsetReasonTests
{
    /// <summary>The toolset's name, as a session asks for it.</summary>
    private const string Gate = "gate";

    /// <summary>What the toolset says while it is off.</summary>
    private const string Words = "The gate is switched off, and is asked again by itself.";

    private static readonly ToolsetContext Context =
        new(new AgentOptions(), new NoWebAccess(new WebLimits()), new EngineLimits());

    /// <summary>A catalogue with one toolset that says this, and lacks these settings.</summary>
    private static AgentCatalog Catalog(Func<IPackContext, ToolsetReason?> reason,
        params string[] missing) =>
        new([], [new FakePack(Gate, [Toolset(reason, missing)])]);

    /// <summary>The toolset: no guide, no tool class, and the settings and reason given.</summary>
    private static PackToolset Toolset(Func<IPackContext, ToolsetReason?> reason, params string[] missing) =>
        new(Gate, "A gate", Skill: null, MissingSettings: _ => missing, CreateTools: _ => [],
            ToolNames: ["gate_look"], Reason: reason);

    /// <summary>A required toolset that is off is refused in its own words, with nothing of a missing setting.</summary>
    [Test]
    public void ARequiredToolsetThatIsOff_IsRefusedInItsOwnWords()
    {
        var catalog = Catalog(_ => new ToolsetReason(Words, IsOff: true));

        var refused = Assert.Throws<ToolsetException>(() => catalog.Resolve([Gate], Context))!;

        Assert.That(refused.Message, Is.EqualTo($"Toolset '{Gate}' is unavailable: {Words}"));
    }

    /// <summary>An optional toolset that is off is left out, and the log says why.</summary>
    [Test]
    public void AnOptionalToolsetThatIsOff_IsSkipped_AndTheLogSaysWhy()
    {
        var catalog = Catalog(_ => new ToolsetReason(Words, IsOff: true));
        TextWriter original = Console.Error;
        var stderr = new StringWriter();
        Console.SetError(stderr);
        IReadOnlyList<ToolsetDefinition> resolved;
        try
        {
            AgentLogging.Configure(null);
            resolved = catalog.Resolve([$"{Gate}?"], Context);
        }
        finally
        {
            Console.SetError(original);
            AgentLogging.Configure(null);
        }

        Assert.That(resolved, Is.Empty);
        Assert.That(stderr.ToString(), Does.Contain($"Optional toolset '{Gate}' left out: {Words}"));
    }

    /// <summary>A toolset that lacks a setting and is also off is told by the setting, which a person can fix first.</summary>
    [Test]
    public void AToolsetThatLacksASettingAndIsOff_SaysTheSetting()
    {
        var catalog = Catalog(_ => new ToolsetReason(Words, IsOff: true), "Gate:Address");

        var refused = Assert.Throws<ToolsetException>(() => catalog.Resolve([Gate], Context))!;

        Assert.That(refused.Message, Is.EqualTo($"Toolset '{Gate}' needs Gate:Address to be set on this instance."));
    }

    /// <summary>A reason that isn't off leaves the toolset in the chat, and its status keeps the words.</summary>
    [Test]
    public void AReasonThatIsNotOff_LeavesTheToolsetLoaded_AndKeepsItsWords()
    {
        var catalog = Catalog(_ => new ToolsetReason("It has been silent since 10:00.", IsOff: false));

        var resolved = catalog.Resolve([Gate], Context);
        var status = resolved.Single().Status(Context);

        Assert.That(resolved.Select(toolset => toolset.Name), Is.EqualTo(new[] { Gate }));
        Assert.That((status.IsAvailable, status.Reason?.Words), Is.EqualTo((true, "It has been silent since 10:00.")));
    }

    /// <summary>A toolset that has nothing to say is as available as it was, with no reason.</summary>
    [Test]
    public void AToolsetWithNoReason_IsAvailable_WithNoWords()
    {
        var catalog = Catalog(_ => null);

        var status = catalog.Resolve([Gate], Context).Single().Status(Context);

        Assert.That((status.IsAvailable, status.Reason), Is.EqualTo((true, (ToolsetReason?)null)));
    }

    /// <summary>
    /// A toolset that was off and comes back loads under the same list, so a failure of the first ask isn't kept.
    /// </summary>
    [Test]
    public void AToolsetThatWasOff_LoadsAgainOnceItIsBack()
    {
        bool off = true;
        var catalog = Catalog(_ => off ? new ToolsetReason(Words, IsOff: true) : null);

        Assert.Throws<ToolsetException>(() => catalog.Resolve([Gate], Context));
        off = false;

        Assert.That(catalog.Resolve([Gate], Context).Select(toolset => toolset.Name), Is.EqualTo(new[] { Gate }));
    }

    /// <summary>Resolving a toolset reads its reason once, so what it says can't disagree with itself.</summary>
    [Test]
    public void Resolve_ReadsTheReasonOncePerToolset()
    {
        int reads = 0;
        var catalog = Catalog(_ =>
        {
            reads++;
            return new ToolsetReason(Words, IsOff: false);
        });

        catalog.Resolve([Gate], Context);

        Assert.That(reads, Is.EqualTo(1));
    }

    /// <summary>A status of a toolset is one reading: the reason is asked once for it.</summary>
    [Test]
    public void AStatus_ReadsTheReasonOnce()
    {
        int reads = 0;
        var definition = ToolsetDefinition.Of(Toolset(_ =>
        {
            reads++;
            return null;
        }));

        var status = definition.Status(Context);
        _ = (status.IsAvailable, status.Reason);

        Assert.That(reads, Is.EqualTo(1));
    }
}
