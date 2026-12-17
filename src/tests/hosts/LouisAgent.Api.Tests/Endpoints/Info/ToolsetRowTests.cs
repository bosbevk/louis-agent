using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Toolsets;
using LouisAgent.Api.Contracts.Info;
using LouisAgent.Api.Endpoints.Info;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web;

namespace LouisAgent.Api.Tests.Endpoints.Info;

/// <summary>
/// A toolset's row says whether a session can load it and, when the toolset says something about itself, its words.
/// The row reads the toolset once, so what is available and what is said never disagree.
/// </summary>
public class ToolsetRowTests
{
    private static readonly ToolsetContext Context =
        new(new AgentOptions(), new NoWebAccess(new WebLimits()), new EngineLimits());

    /// <summary>A toolset that lacks these settings and says this.</summary>
    private static ToolsetDefinition Toolset(Func<IPackContext, ToolsetReason?> reason, params string[] missing) =>
        ToolsetDefinition.Of(new PackToolset("gate", "A gate", Skill: null, MissingSettings: _ => missing,
            CreateTools: _ => [], Reason: reason));

    /// <summary>A toolset that says it is off isn't available, and its row has the words.</summary>
    [Test]
    public void AToolsetThatIsOff_IsNotAvailable_AndItsRowHasTheWords()
    {
        var row = ToolsetRow.Of(Toolset(_ => new ToolsetReason("The gate is dark.", IsOff: true)), Context);

        Assert.That((row.Available, row.Reason, row.MissingSettings), Is.EqualTo((false, "The gate is dark.",
            Array.Empty<string>())));
    }

    /// <summary>A toolset that says something without being off is available, with the words beside it.</summary>
    [Test]
    public void AToolsetThatSaysSomething_IsStillAvailable_WithTheWords()
    {
        var row = ToolsetRow.Of(Toolset(_ => new ToolsetReason("Silent since 10:00.", IsOff: false)), Context);

        Assert.That((row.Available, row.Reason), Is.EqualTo((true, "Silent since 10:00.")));
    }

    /// <summary>A toolset with nothing to say has no reason in its row.</summary>
    [Test]
    public void AToolsetWithNothingToSay_HasNoReason()
    {
        var row = ToolsetRow.Of(Toolset(_ => null), Context);

        Assert.That((row.Available, row.Reason), Is.EqualTo((true, (string?)null)));
    }

    /// <summary>A row asks the toolset's reason once, whatever the row says.</summary>
    [Test]
    public void ARow_ReadsTheReasonOnce()
    {
        int reads = 0;

        _ = ToolsetRow.Of(Toolset(_ =>
        {
            reads++;
            return new ToolsetReason("Dark.", IsOff: true);
        }), Context);

        Assert.That(reads, Is.EqualTo(1));
    }

    /// <summary>A toolset that lacks a setting says so in its row, as it did.</summary>
    [Test]
    public void AToolsetThatLacksASetting_ListsIt()
    {
        var row = ToolsetRow.Of(Toolset(_ => null, "Gate:Address"), Context);

        Assert.That((row.Available, row.MissingSettings), Is.EqualTo((false, new[] { "Gate:Address" })));
    }
}
