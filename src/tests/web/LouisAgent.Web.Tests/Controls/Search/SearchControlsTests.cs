using LouisAgent.Web.Controls.Search;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace LouisAgent.Web.Tests.Controls.Search;

/// <summary>
/// A search window over the page: its box hands back the query as it is typed and each key, its results are marked
/// when chosen, a line heads a group or says nothing was found, and a button opens it with its shortcut.
/// </summary>
public class SearchControlsTests
{
    [Test]
    public void TheWindow_HandsBackItsQuery_AndEachKey_AndClosesOnItsBackdrop()
    {
        using var ctx = new BunitContext();
        string? query = null;
        var keys = new List<string>();
        int closed = 0;
        RenderFragment results = builder => builder.AddContent(0, "results");

        var cut = ctx.Render<SearchDialog>(p => p
            .Add(window => window.Label, "Search the chats").Add(window => window.InputId, "search-input")
            .Add(window => window.Placeholder, "Search…").Add(window => window.QueryChanged, text => query = text)
            .Add(window => window.OnKeyDown, (KeyboardEventArgs key) => keys.Add(key.Key))
            .Add(window => window.OnClose, () => closed++).Add(window => window.ChooseText, "choose")
            .Add(window => window.OpenText, "open").Add(window => window.ChildContent, results));
        cut.Find("#search-input").Input("bread");
        cut.Find("#search-input").KeyDown(Key.Down);
        cut.Find(".search-backdrop").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".search-dialog").GetAttribute("aria-label"), Is.EqualTo("Search the chats"));
            Assert.That(query, Is.EqualTo("bread"));
            Assert.That(keys, Is.EqualTo(new[] { "ArrowDown" }));
            Assert.That(closed, Is.EqualTo(1));
            Assert.That(cut.Find(".search-results").TextContent, Is.EqualTo("results"));
            Assert.That(cut.Find(".search-foot").TextContent, Does.Contain("choose").And.Contain("open"));
        });
    }

    [Test]
    public void AResult_IsItsTitle_ItsSnippet_AndItsTag_MarkedWhenChosen()
    {
        using var ctx = new BunitContext();
        int chosen = 0;

        var cut = ctx.Render<SearchResult>(p => p
            .Add(result => result.Icon, "chat").Add(result => result.Title, "Prices")
            .Add(result => result.Snippet, "…bread…").Add(result => result.Tag, "Archived")
            .Add(result => result.Selected, true).Add(result => result.OnClick, () => chosen++));
        cut.Find("button").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("button").ClassName, Is.EqualTo("search-result selected"));
            Assert.That(cut.Find(".search-text strong").TextContent, Is.EqualTo("Prices"));
            Assert.That(cut.Find(".search-text small").TextContent, Is.EqualTo("…bread…"));
            Assert.That(cut.Find(".search-tag").TextContent, Is.EqualTo("Archived"));
            Assert.That(chosen, Is.EqualTo(1));
        });
    }

    [TestCase(SearchLineKind.Group, "search-group")]
    [TestCase(SearchLineKind.Nothing, "search-none")]
    public void ALine_HeadsAGroup_OrSaysNothingWasFound(SearchLineKind kind, string classes)
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<SearchLine>(p => p.Add(line => line.Text, "Recent").Add(line => line.Kind, kind));

        Assert.That(cut.Find("div").ClassName, Is.EqualTo(classes));
    }

    [Test]
    public void TheButton_OpensTheWindow_WithItsShortcut()
    {
        using var ctx = new BunitContext();
        int opened = 0;

        var cut = ctx.Render<SearchButton>(p => p
            .Add(button => button.Text, "Search").Add(button => button.OnClick, () => opened++));
        cut.Find("button").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("button").GetAttribute("aria-keyshortcuts"), Is.EqualTo("Control+K Meta+K"));
            Assert.That(cut.Find("button kbd").TextContent, Is.EqualTo("Ctrl K"));
            Assert.That(opened, Is.EqualTo(1));
        });
    }
}
