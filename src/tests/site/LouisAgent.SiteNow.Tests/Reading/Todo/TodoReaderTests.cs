using LouisAgent.SiteNow.Reading;
using LouisAgent.SiteNow.Reading.Todo;
using LouisAgent.Web.Now.Phases;

namespace LouisAgent.SiteNow.Tests.Reading.Todo;

/// <summary>
/// The TODO's open table turns into rows: each item's id, its headline cut by the same rules as the work log's, how
/// many children its words say it has, and its phase. It reads a copy of the real TODO.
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
    /// An open row's phase is the first word of its Phase cell, the rest of the cell being notes: "Now, next" is now,
    /// and "Waiting for evidence" is waiting.
    /// </summary>
    [TestCase("F41", WorkPhase.Now)]
    [TestCase("F151", WorkPhase.Now)]
    [TestCase("F158", WorkPhase.Next)]
    [TestCase("CL66", WorkPhase.Later)]
    [TestCase("CL34", WorkPhase.Cleanups)]
    [TestCase("FX61", WorkPhase.Fixes)]
    [TestCase("FX252", WorkPhase.Waiting)]
    public void AnOpenRow_ReadsItsPhase_FromThePhaseCellsFirstWord(string id, WorkPhase phase)
    {
        var rows = TodoReader.Read(RepositoryCopies.Todo);

        var row = rows.Single(row => row.Id == new ItemId(id));
        Assert.That(row.Phase, Is.EqualTo(phase));
    }

    /// <summary>Every open row of the real TODO names a phase the reader knows.</summary>
    [Test]
    public void EveryOpenRow_HasAPhase() =>
        Assert.That(TodoReader.Read(RepositoryCopies.Todo).Where(row => row.Phase is null).Select(row => row.Id.Text),
            Is.Empty);

    /// <summary>
    /// A row whose Phase cell is empty, or starts with a word that is no phase, has none, so the board draws no badge
    /// for it rather than a phase made up.
    /// </summary>
    [TestCase("| F900 | A thing |  | Detail |")]
    [TestCase("| F900 | A thing | Someday, maybe | Detail |")]
    public void ARowWithNoPhaseItKnows_HasNone(string line)
    {
        string todo = $"## Open (1)\n\n| Id | What | Phase | Detail |\n|---|---|---|---|\n{line}\n";

        var rows = TodoReader.Read(todo);

        Assert.That(rows.Single().Phase, Is.Null);
    }

    /// <summary>
    /// A row's children are as many as its words say it has, "seven children"; a row that names its children
    /// without saying how many, as F41 does, or names none, has no count, since its list may not be whole.
    /// </summary>
    [TestCase("F169", 7)]
    [TestCase("F151", 8)]
    [TestCase("F157", 4)]
    [TestCase("F130", 3)]
    [TestCase("F131", 7)]
    [TestCase("F41", 0)]
    [TestCase("F43", 0)]
    [TestCase("F133", 0)]
    [TestCase("F92", 0)]
    public void ARow_HasTheChildrenItsWordsCount(string id, int children)
    {
        var rows = TodoReader.Read(RepositoryCopies.Todo).ToDictionary(row => row.Id.Text);

        Assert.That(rows[id].Children, Is.EqualTo(children));
    }
}
