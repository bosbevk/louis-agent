using LouisAgent.SiteNow.Reading;
using LouisAgent.SiteNow.Reading.Todo;

namespace LouisAgent.SiteNow.Tests.Reading.Todo;

/// <summary>
/// The TODO's open table turns into rows: each item's id, its headline cut by the same rules as the work log's, and
/// the parts its words name. It reads a copy of the real TODO.
/// </summary>
public class TodoReaderTests
{
    /// <summary>Every open row is read, in the TODO's order, and nothing from the other sections.</summary>
    [Test]
    public void TheOpenTable_IsRead_AndNothingElse()
    {
        var rows = TodoReader.Read(RepositoryCopies.Todo);

        Assert.That(rows, Has.Count.EqualTo(111), "the open table says it holds 111");
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].Id, Is.EqualTo(new ItemId("F41")));
            Assert.That(rows[^1].Id, Is.EqualTo(new ItemId("CL76")));
        });
    }

    /// <summary>An open row reads as its headline, cut where the work log's would be.</summary>
    [TestCase("F41", "Drafts and approvals")]
    [TestCase("F169", "The framework's site, as the design review picked it")]
    [TestCase("F172", "What we are building, and what just landed")]
    [TestCase("F92", "Voice")]
    public void AnOpenRow_ReadsAsItsHeadline(string id, string headline)
    {
        var rows = TodoReader.Read(RepositoryCopies.Todo);

        var row = rows.Single(row => row.Id == new ItemId(id));
        Assert.That(row.Headline, Is.EqualTo(headline));
    }

    /// <summary>
    /// The parts a row names are its own children, each once: F169's names F169.1 to F169.7, and F173's mention of
    /// F157.5, another item's child, isn't one of F173's.
    /// </summary>
    [Test]
    public void ARow_NamesItsOwnParts()
    {
        var rows = TodoReader.Read(RepositoryCopies.Todo).ToDictionary(row => row.Id.Text);

        Assert.Multiple(() =>
        {
            Assert.That(rows["F169"].Parts.Select(part => part.Text),
                Is.EqualTo(new[] { "F169.1", "F169.2", "F169.3", "F169.4", "F169.5", "F169.6", "F169.7" }));
            Assert.That(rows["F173"].Parts, Is.Empty);
            Assert.That(rows["F92"].Parts, Is.Empty);
        });
    }
}
