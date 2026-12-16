namespace LouisAgent.Core.Tests.Ratchets;

/// <summary>
/// A ratchet's list is read from its file without its comments, and it says which files are missing from it and
/// which of its files are stale.
/// </summary>
public class RatchetListTests
{
    /// <summary>The comment lines, the blank lines and the spaces round a name are not part of the list.</summary>
    [Test]
    public void TheFile_IsRead_WithoutCommentsBlanksOrSpaces()
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, "# a comment\n\n  a/One.cs  \n   \nb/Two.cs\n");

        try
        {
            Assert.That(RatchetList.From(path).Files, Is.EquivalentTo(new[] { "a/One.cs", "b/Two.cs" }));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A file that is not there is an empty list, so a ratchet with no list yet names every file.</summary>
    [Test]
    public void AMissingFile_IsAnEmptyList() =>
        Assert.That(RatchetList.From(Path.Combine(Path.GetTempPath(), "no-such-list.txt")).Files, Is.Empty);

    /// <summary>A file that is not listed is reported, and a listed one that is gone is stale.</summary>
    [Test]
    public void TheList_IsCheckedBothWays()
    {
        var list = ListOf("a/Listed.cs", "a/Gone.cs");
        var files = new[] { "a/Listed.cs", "a/New.cs" };

        Assert.Multiple(() =>
        {
            Assert.That(list.FindUnlisted(files), Is.EqualTo(new[] { "a/New.cs" }));
            Assert.That(list.FindStale(files), Is.EqualTo(new[] { "a/Gone.cs" }));
        });
    }

    /// <summary>Both answers come in ordinal order, so a capital letter comes before a small one.</summary>
    [Test]
    public void TheAnswers_AreInOrdinalOrder()
    {
        var list = ListOf("z/Stale.cs", "B/Stale.cs", "a/Stale.cs");
        var files = new[] { "z/New.cs", "B/New.cs", "a/New.cs" };

        Assert.Multiple(() =>
        {
            Assert.That(list.FindUnlisted(files), Is.EqualTo(new[] { "B/New.cs", "a/New.cs", "z/New.cs" }));
            Assert.That(list.FindStale(files), Is.EqualTo(new[] { "B/Stale.cs", "a/Stale.cs", "z/Stale.cs" }));
        });
    }

    /// <summary>A list made of the given names, through a file as a real one is.</summary>
    private static RatchetList ListOf(params string[] names)
    {
        var path = Path.GetTempFileName();

        try
        {
            File.WriteAllLines(path, names);

            return RatchetList.From(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
