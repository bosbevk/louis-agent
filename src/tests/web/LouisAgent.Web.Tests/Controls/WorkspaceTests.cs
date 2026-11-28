using LouisAgent.Web.Controls.Explorer;
using LouisAgent.Web.Controls.Workspace;

namespace LouisAgent.Web.Tests.Controls;

/// <summary>
/// The parts a workspace's tools are drawn with: a list beside what is open, a file's header over its body, code
/// with its line numbers, a diff's lines by kind, a tree of folders and files, and a list's rows a person picks.
/// </summary>
public class WorkspaceTests
{
    [Test]
    public void ASplit_HoldsItsListBesideWhatIsOpen()
    {
        using var ctx = new BunitContext();

        var split = ctx.Render<SplitView>(p => p.Add(view => view.Side, "<i>tree</i>").AddChildContent("<b>file</b>"));

        Assert.Multiple(() =>
        {
            Assert.That(split.Find(".pack-split > nav").TextContent, Is.EqualTo("tree"));
            Assert.That(split.Find(".pack-split > .pack-detail").TextContent, Is.EqualTo("file"));
        });
    }

    [Test]
    public void AFile_HasItsHeader_OverItsBody()
    {
        using var ctx = new BunitContext();

        var file = ctx.Render<FileView>(p => p
            .Add(view => view.Title, "src/a.cs").Add(view => view.Meta, "<i>12 lines</i>")
            .Add(view => view.Actions, "<button>Close</button>").AddChildContent("<pre>code</pre>"));

        Assert.Multiple(() =>
        {
            Assert.That(file.Find(".file-viewer .file-path").TextContent, Is.EqualTo("src/a.cs"));
            Assert.That(file.Find(".file-meta").TextContent, Is.EqualTo("12 lines"));
            Assert.That(file.Find(".file-actions button").TextContent, Is.EqualTo("Close"));
            Assert.That(file.Find(".file-body").TextContent, Is.EqualTo("code"));
        });
    }

    [Test]
    public void Code_HasItsLineNumbers_AndABoxAScriptFills()
    {
        using var ctx = new BunitContext();

        var code = ctx.Render<CodeView>(p => p.Add(view => view.Gutter, "1\n2"));

        Assert.Multiple(() =>
        {
            Assert.That(code.Find("pre.gutter").TextContent, Is.EqualTo("1\n2"));
            Assert.That(code.Find("pre.code > code").ChildElementCount, Is.Zero);
        });
    }

    [Test]
    public void ADiff_DrawsALineByItsKind_OrSaysThereIsNone()
    {
        using var ctx = new BunitContext();
        DiffLine[] lines =
            [new(DiffLineKind.Added, "", "4", "var a = 1;"), new(DiffLineKind.Hunk, "", "", "@@ -1 +1 @@")];

        var diff = ctx.Render<DiffLines>(p =>
            p.Add(view => view.Lines, lines).Add(view => view.Empty, "No differences."));
        var none = ctx.Render<DiffLines>(p => p.Add(view => view.Lines, []).Add(view => view.Empty, "No differences."));

        Assert.Multiple(() =>
        {
            Assert.That(diff.FindAll(".diff-row").Select(row => row.ClassList.Last()),
                Is.EqualTo(new[] { "diff-add", "diff-hunk" }));
            Assert.That(diff.Find(".diff-row .diff-text").TextContent, Is.EqualTo("var a = 1;"));
            Assert.That(none.Find(".diff-note").TextContent, Is.EqualTo("No differences."));
        });
    }

    [Test]
    public void ATree_OpensAFolder_AndOpensAFile_ButNotALockedOne()
    {
        using var ctx = new BunitContext();
        int toggled = 0;
        int opened = 0;

        var folder = ctx.Render<TreeFolder>(p => p
            .Add(row => row.Name, "src").Add(row => row.Depth, 1).Add(row => row.Open, true)
            .Add(row => row.OnToggle, () => toggled++).AddChildContent("<ul><li>a.cs</li></ul>"));
        var file = ctx.Render<TreeFile>(p => p
            .Add(row => row.Name, "a.cs").Add(row => row.Selected, true).Add(row => row.OnOpen, () => opened++));
        var locked = ctx.Render<TreeFile>(p => p.Add(row => row.Name, ".env").Add(row => row.Locked, true));
        folder.Find("button.tree-row.folder").Click();
        file.Find("button.tree-row.file").Click();

        Assert.Multiple(() =>
        {
            Assert.That(folder.Find("li > button").GetAttribute("style"), Is.EqualTo("padding-left:20px"));
            Assert.That(folder.Find("li > ul li").TextContent, Is.EqualTo("a.cs"));
            Assert.That(toggled, Is.EqualTo(1));
            Assert.That(file.Find("button.tree-row").ClassList, Does.Contain("selected"));
            Assert.That(opened, Is.EqualTo(1));
            Assert.That(locked.FindAll("button"), Is.Empty);
            Assert.That(locked.Find(".tree-row.locked").TextContent, Does.Contain(".env"));
        });
    }

    [Test]
    public void APickedRow_IsTicked_AndOpensWhatItNames()
    {
        using var ctx = new BunitContext();
        int ticked = 0;
        int opened = 0;

        var row = ctx.Render<PickRow>(p => p
            .Add(pick => pick.Name, "a.cs").Add(pick => pick.Detail, "src").Add(pick => pick.Letter, "M")
            .Add(pick => pick.Selected, true).Add(pick => pick.Picked, true)
            .Add(pick => pick.OnPick, () => ticked++).Add(pick => pick.OnOpen, () => opened++));
        row.Find("input[type=checkbox]").Change(false);
        row.Find("button.change-file").Click();
        var group = ctx.Render<GroupHead>(p => p.Add(head => head.Title, "Staged").Add(head => head.Count, 2));
        var pane = ctx.Render<PaneHead>(p =>
            p.Add(head => head.Title, "⎇ main").Add(head => head.RefreshTitle, "Refresh"));

        Assert.Multiple(() =>
        {
            Assert.That(row.Find(".change-row").ClassList, Does.Contain("selected"));
            Assert.That(row.Find(".change-name").TextContent, Is.EqualTo("a.cs"));
            Assert.That(row.Find(".letter").ClassList, Does.Contain("letter-M"));
            Assert.That(ticked, Is.EqualTo(1));
            Assert.That(opened, Is.EqualTo(1));
            Assert.That(group.Find(".group-head").TextContent, Does.Contain("Staged").And.Contain("2"));
            Assert.That(pane.Find(".changes-head .branch").TextContent, Is.EqualTo("⎇ main"));
            Assert.That(pane.Find(".changes-head button").GetAttribute("title"), Is.EqualTo("Refresh"));
        });
    }
}
