using LouisAgent.SiteNow.Reading;
using LouisAgent.SiteNow.Reading.Commits;

namespace LouisAgent.SiteNow.Tests.Reading.Commits;

/// <summary>
/// A commit's subject names its item in its scope, <c>feat(f169.7): …</c>, and the scopes turn into the last day
/// each item had a commit.
/// </summary>
public class CommitScopesTests
{
    /// <summary>A day in the three weeks the page looks at.</summary>
    private static readonly DateOnly Day = new(2026, 11, 25);

    /// <summary>A scope that is an item's id names that item, upper-cased as the work feed writes it.</summary>
    [TestCase("feat(f169.7): the sequence drawn for a phone", "F169.7")]
    [TestCase("fix(fx304): the diagrams test reads the new folder", "FX304")]
    [TestCase("docs(cl79): the engine's one way in", "CL79")]
    [TestCase("refactor(F172)!: the readers in a folder each", "F172")]
    public void AScope_NamesItsItem(string subject, string id)
    {
        var commit = new Commit(subject, Day);

        var days = CommitScopes.Read([commit]);

        Assert.That(days, Is.EquivalentTo(new Dictionary<ItemId, DateOnly> { [new ItemId(id)] = Day }));
    }

    /// <summary>A subject with no scope, a merge, or a scope that is no item's id names nothing.</summary>
    [TestCase("Merge pull request #644 from bosbevk/feature/F172-what-we-are-building")]
    [TestCase("docs(roadmap): the dates table")]
    [TestCase("feat: a commit with no scope (f169)")]
    [TestCase("Update TODO.md")]
    [TestCase("feat(f169.7 the bracket never closes")]
    public void ASubject_WithNoItemInItsScope_NamesNothing(string subject)
    {
        var commit = new Commit(subject, Day);

        var days = CommitScopes.Read([commit]);

        Assert.That(days, Is.Empty);
    }

    /// <summary>An item with several commits keeps the latest day, whatever order they come in.</summary>
    [Test]
    public void AnItem_KeepsItsLatestDay()
    {
        Commit[] commits =
        [
            new("feat(f169.7): the steps down the page", new DateOnly(2026, 11, 20)),
            new("fix(f169.7): a step's label", Day),
            new("test(f169.7): the phone's sequence", new DateOnly(2026, 11, 22)),
        ];

        var days = CommitScopes.Read(commits);

        Assert.That(days, Is.EquivalentTo(new Dictionary<ItemId, DateOnly> { [new ItemId("F169.7")] = Day }));
    }
}
