using LouisAgent.Abstractions.Testing.Messages;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Core.Tests.Messages;

/// <summary>
/// A message's template must exist and its braces must all belong to named holes. These samples hold the checks to
/// each kind of fault, so a broken template is named rather than passed over.
/// </summary>
public class MessageTemplatesTests
{
    /// <summary>A message enum with a member of each kind.</summary>
    private enum SampleMessage
    {
        NoText,

        [Description("")] EmptyText,

        [Description("Called {0} times.")] Positional,

        [Description("Called a tool}.")] StrayBrace,

        [Description("Called {Tool times.")] Unclosed,

        [Description("Called {Tool} {Count} times.")]
        WellFormed,

        [Description("{Na{X}me} {Name}")] HoleInsideAHole,
    }

    /// <summary>A message enum whose members share values, with one member that has a value and text of its own.</summary>
    private enum SharedMessage
    {
        [Description("Valid")] First,

        Missing = First,

        [Description("Its own")] Second,

        OwnText = Second,

        [Description("Alone")] Lone,
    }

    /// <summary>A member sharing another's value has no text of its own, so each group is named once.</summary>
    [Test]
    public void AMemberSharingAnotherMembersValue_IsAbsent() =>
        Assert.That(MessageTemplates.FindAbsent([typeof(SharedMessage)]),
            Has.Exactly(2).Items
                .And.One.Matches<string>(line =>
                    line.Contains("SharedMessage.First") && line.Contains("SharedMessage.Missing"))
                .And.One.Matches<string>(line =>
                    line.Contains("SharedMessage.Second") && line.Contains("SharedMessage.OwnText"))
                .And.None.Contain("SharedMessage.Lone"));

    /// <summary>A member with no text, and one with an empty text, are named; the others are not.</summary>
    [Test]
    public void AMemberWithNoText_IsAbsent() =>
        Assert.That(MessageTemplates.FindAbsent([typeof(SampleMessage)]),
            Has.Exactly(2).Items
                .And.One.Contain("SampleMessage.NoText")
                .And.One.Contain("SampleMessage.EmptyText"));

    /// <summary>A positional hole, a stray brace and an unclosed hole are each named, with the template.</summary>
    [Test]
    public void ABraceThatBelongsToNoNamedHole_IsMalformed() =>
        Assert.That(MessageTemplates.FindMalformed([typeof(SampleMessage)]),
            Has.Exactly(4).Items
                .And.One.Contain("SampleMessage.Positional").And.One.Contain("Called {0} times.")
                .And.One.Contain("SampleMessage.StrayBrace")
                .And.One.Contain("SampleMessage.Unclosed")
                .And.One.Contain("SampleMessage.HoleInsideAHole"));

    /// <summary>A hole inside another hole is still a stray brace, even when taking it out leaves a named hole.</summary>
    [Test]
    public void AHoleInsideAnotherHole_IsMalformed() =>
        Assert.That(MessageTemplates.FindMalformed([typeof(SampleMessage)]),
            Has.One.Contain("SampleMessage.HoleInsideAHole").And.One.Contain("{Na{X}me} {Name}"));

    /// <summary>A template whose holes are all named is neither absent nor malformed.</summary>
    [Test]
    public void AWellFormedTemplate_IsNamedByNeither()
    {
        Assert.That(MessageTemplates.FindAbsent([typeof(SampleMessage)]),
            Has.None.Contain(nameof(SampleMessage.WellFormed)));
        Assert.That(MessageTemplates.FindMalformed([typeof(SampleMessage)]),
            Has.None.Contain(nameof(SampleMessage.WellFormed)));
    }

    /// <summary>A member with no text is for the check of absent texts to name; this one must not throw.</summary>
    [Test]
    public void AMemberWithNoText_IsNotMalformed()
    {
        Assert.That(() => MessageTemplates.FindMalformed([typeof(SampleMessage)]), Throws.Nothing);
        Assert.That(MessageTemplates.FindMalformed([typeof(SampleMessage)]),
            Has.None.Contain(nameof(SampleMessage.NoText)));
    }
}
