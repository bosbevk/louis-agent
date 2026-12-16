using System.Reflection;
using LouisAgent.Site.Admin;
using LouisAgent.Site.Content;
using LouisAgent.Site.Resumes;
using LouisAgent.Site.Tests.Admin.Forms;
using LouisAgent.Web.Layout;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Site.Tests.Admin;

/// <summary>
/// F142, Louis: "can we have a resume area for the admin section where I can edit my resume in a userfriendly
/// manner?", then "can we not just edit it inline?". The editor is the CV's own page inside the admin, with a small
/// form beside it for what the page doesn't draw. It opens on the copy the API holds, keeps every edit in a draft,
/// and sends the draft only when he saves.
/// </summary>
public class ResumeEditorTests
{
    /// <summary>The summary on the editor's sheet, drawn by the page's own view.</summary>
    private const string SheetSummary = ".resume-sheet .profile .summary";

    /// <summary>The CV with this headline, which the page never draws.</summary>
    private static Resume With(string headline) =>
        Cv.Resume with { Basics = Cv.Resume.Basics with { Label = headline } };

    /// <summary>The editor, once it has the API's copy.</summary>
    private static IRenderedComponent<ResumeEditor> Open(BunitContext ctx)
    {
        var editor = ctx.Render<ResumeEditor>();
        editor.WaitForAssertion(() => Assert.That(editor.FindAll("[data-part=resume-editor]"), Has.Count.EqualTo(1)),
            TimeSpan.FromSeconds(10));
        return editor;
    }

    /// <summary>It is a page of the admin, inside its frame, so it sits behind the admin's key.</summary>
    [Test]
    public void TheEditor_IsAPageOfTheAdmin()
    {
        var page = typeof(ResumeEditor);

        Assert.Multiple(() =>
        {
            Assert.That(page.GetCustomAttribute<RouteAttribute>()!.Template, Is.EqualTo("/admin/resume"));
            Assert.That(page.GetCustomAttribute<LayoutAttribute>()!.LayoutType, Is.EqualTo(typeof(AdminFrame)));
        });
    }

    /// <summary>
    /// FX153, Louis, on louis-agent.dev: "this should be behind the key it is not". Without the admin's key the
    /// editor does not open: no page, no form, only the place to enter the key. The CV is public, but its editor
    /// is the admin's.
    /// </summary>
    [Test]
    public void WithoutTheKey_TheEditorDoesNotOpen()
    {
        var api = new CvApi(Cv.Resume) { Locked = true };
        using var ctx = api.Context();

        var editor = ctx.Render<ResumeEditor>();
        editor.WaitForAssertion(() => Assert.That(editor.FindAll("[data-part=admin-gate]"), Has.Count.EqualTo(1)),
            TimeSpan.FromSeconds(10));

        Assert.Multiple(() =>
        {
            Assert.That(editor.FindAll("[data-part=admin-gate] input[type=password]"), Has.Count.EqualTo(1),
                "the key is asked for");
            // The key box is a framework field too, so the editor's own fields are those outside it.
            Assert.That(editor.FindAll("[data-part=resume-editor], .resume-sheet, button[data-part=draft-save]")
                    .Concat(editor.FindAll(".field-box").Where(box => box.Closest("[data-part=admin-gate]") is null)),
                Is.Empty);
        });
    }

    /// <summary>Once a key the API takes is saved, the editor opens, with no reload of the page.</summary>
    [Test]
    public void OnceAKeyIsSaved_TheEditorOpens()
    {
        var api = new CvApi(Cv.Resume) { Locked = true };
        using var ctx = api.Context();
        var editor = ctx.Render<ResumeEditor>();
        editor.WaitForAssertion(() => Assert.That(editor.FindAll("[data-part=admin-gate]"), Has.Count.EqualTo(1)),
            TimeSpan.FromSeconds(10));

        api.Locked = false;
        editor.Find("[data-part=admin-gate] input[type=password]").Change("the-admin-key");
        editor.Find("[data-part=admin-gate] button").Click();

        editor.WaitForAssertion(() => Assert.That(editor.FindAll("[data-part=resume-editor]"), Has.Count.EqualTo(1)),
            TimeSpan.FromSeconds(10));
        Assert.That(editor.FindAll("[data-part=admin-gate]"), Is.Empty);
    }

    /// <summary>It opens on the copy the API holds, drawn as the page draws it, with nothing to save.</summary>
    [Test]
    public void TheEditor_OpensOnTheApisCopy_DrawnAsThePage()
    {
        var api = new CvApi(With("Kept by the API"));
        using var ctx = api.Context();

        var editor = Open(ctx);

        Assert.Multiple(() =>
        {
            Assert.That(editor.Find(SheetSummary).TextContent, Is.EqualTo(Cv.Resume.Basics.Summary));
            Assert.That(editor.Find(".resume-sheet img.profile-photo").GetAttribute("src"), Is.EqualTo(Cv.Photo));
            Assert.That(editor.Box("Headline").GetAttribute("value"), Is.EqualTo("Kept by the API"));
            Assert.That(editor.Find("[data-part=draft-state]").TextContent, Is.EqualTo("No changes"));
            Assert.That(editor.Find("button[data-part=draft-save]").HasAttribute("disabled"), Is.True);
        });
    }

    /// <summary>An edit is kept in the draft, to be saved or dropped, and nothing reaches the site yet.</summary>
    [Test]
    public async Task AnEdit_IsADraft_UntilItIsSaved()
    {
        var api = new CvApi(Cv.Resume);
        using var ctx = api.Context();
        var editor = Open(ctx);

        await editor.Box("Headline").InputAsync("Typed just now");

        Assert.Multiple(() =>
        {
            Assert.That(editor.Find("[data-part=draft-state]").TextContent, Is.EqualTo("Unsaved changes"));
            Assert.That(editor.Find("button[data-part=draft-save]").HasAttribute("disabled"), Is.False);
            Assert.That(editor.Find("button[data-part=draft-discard]").HasAttribute("disabled"), Is.False);
            Assert.That(api.Saves, Is.Empty, "nothing reaches the site until it is saved");
        });
    }

    /// <summary>
    /// Step 7b: the page in the editor is the editor. His name is clicked and retyped where it stands, the page shows
    /// the new name at once, and it is a draft like any other edit.
    /// </summary>
    [Test]
    public async Task WordsOnThePage_AreRetypedWhereTheyStand()
    {
        var api = new CvApi(Cv.Resume);
        using var ctx = api.Context();
        var editor = Open(ctx);

        await editor.Find(".resume-sheet h1 .inline-read").ClickAsync();
        await editor.Find(".resume-sheet h1 .inline-box").InputAsync("Louis J Marais");
        await editor.Find(".resume-sheet h1 .inline-box").KeyDownAsync(Key.Enter);

        Assert.Multiple(() =>
        {
            Assert.That(editor.Find(".resume-sheet h1").TextContent, Is.EqualTo("Louis J Marais"));
            Assert.That(editor.Find("[data-part=draft-state]").TextContent, Is.EqualTo("Unsaved changes"));
            Assert.That(api.Saves, Is.Empty);
        });
    }

    /// <summary>Save sends the whole draft to the API, and what the API kept is then the saved CV.</summary>
    [Test]
    public void Save_SendsTheDraft()
    {
        var api = new CvApi(Cv.Resume);
        using var ctx = api.Context();
        var editor = Open(ctx);
        editor.Box("Headline").Input("Saved from the admin");

        editor.Find("button[data-part=draft-save]").Click();
        editor.WaitForAssertion(
            () => Assert.That(editor.Find("[data-part=draft-state]").TextContent, Does.StartWith("Saved")),
            TimeSpan.FromSeconds(10));

        Assert.Multiple(() =>
        {
            Assert.That(api.Saves, Has.Count.EqualTo(1));
            Assert.That(ResumeReader.Read(api.Saves[0]).Basics.Label, Is.EqualTo("Saved from the admin"));
            Assert.That(ResumeReader.Read(api.Saves[0]).Work, Has.Count.EqualTo(Cv.Resume.Work.Count), "the whole CV");
            Assert.That(api.Held.Basics.Label, Is.EqualTo("Saved from the admin"));
            Assert.That(editor.Find("button[data-part=draft-save]").HasAttribute("disabled"), Is.True);
        });
    }

    /// <summary>A save the API refuses says why, in the API's words, and the draft is still there to fix.</summary>
    [Test]
    public void ARefusedSave_SaysWhy_AndKeepsTheDraft()
    {
        var api = new CvApi(Cv.Resume) { Refusal = "The CV holds an ID number." };
        using var ctx = api.Context();
        var editor = Open(ctx);
        editor.Box("Headline").Input("Not kept yet");

        editor.Find("button[data-part=draft-save]").Click();
        editor.WaitForAssertion(() => Assert.That(editor.FindAll("[data-part=admin-gate]"), Has.Count.EqualTo(1)),
            TimeSpan.FromSeconds(10));

        Assert.Multiple(() =>
        {
            Assert.That(editor.Find("[data-part=admin-gate]").TextContent, Does.Contain("The CV holds an ID number."));
            Assert.That(editor.Box("Headline").GetAttribute("value"), Is.EqualTo("Not kept yet"));
            Assert.That(editor.Find("[data-part=draft-state]").TextContent, Is.EqualTo("Unsaved changes"));
        });
    }

    /// <summary>Discard puts the saved CV back.</summary>
    [Test]
    public async Task Discard_PutsTheSavedCvBack()
    {
        var api = new CvApi(With("As saved"));
        using var ctx = api.Context();
        var editor = Open(ctx);
        await editor.Box("Headline").InputAsync("A change of mind");

        await editor.Find("button[data-part=draft-discard]").ClickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(editor.Box("Headline").GetAttribute("value"), Is.EqualTo("As saved"));
            Assert.That(editor.Find("[data-part=draft-state]").TextContent, Is.EqualTo("No changes"));
        });
    }
}
