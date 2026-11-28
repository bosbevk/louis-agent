using LouisAgent.Packs.Git.Web.Changes;
using LouisAgent.Packs.Git.Web.Views.Changes;
using LouisAgent.Web.Controls.Workspace;

namespace LouisAgent.Packs.Git.Web.Tests.Views.Changes;

/// <summary>A diff's rows as the framework's lines: each kind the diff reader writes becomes the line's kind.</summary>
public class DiffRowLinesTests
{
    [Test]
    public void EachRowsKind_BecomesItsLinesKind()
    {
        DiffRow[] rows =
        [
            new("hunk", "", "", "@@ -1 +1 @@"), new("ctx", "1", "1", "a"), new("add", "", "2", "b"),
            new("del", "2", "", "c"), new("note", "", "", "Binary files differ")
        ];

        var lines = DiffRowLines.Of(rows);

        Assert.Multiple(() =>
        {
            Assert.That(lines.Select(line => line.Kind), Is.EqualTo(new[]
            {
                DiffLineKind.Hunk, DiffLineKind.Kept, DiffLineKind.Added, DiffLineKind.Removed, DiffLineKind.Note
            }));
            Assert.That(lines[2], Is.EqualTo(new DiffLine(DiffLineKind.Added, "", "2", "b")));
        });
    }
}
