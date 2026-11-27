using LouisAgent.Web.Controls.Forms;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Forms;

/// <summary>
/// A form a person fills in and sends: its fields in a column, its main button under them, and Enter or the button
/// both sending it, so the browser sees a real form and offers what it saved.
/// </summary>
public class FormBoxTests
{
    /// <summary>A form holding one box and its button, which counts how often it was sent.</summary>
    private static IRenderedComponent<FormBox> Render(BunitContext ctx, Action onSubmit, bool busy = false)
    {
        RenderFragment fields = builder =>
        {
            builder.OpenElement(0, "input");
            builder.CloseElement();
            builder.OpenComponent<SubmitButton>(1);
            builder.AddComponentParameter(2, nameof(SubmitButton.Text), "Sign in");
            builder.AddComponentParameter(3, nameof(SubmitButton.Disabled), busy);
            builder.CloseComponent();
        };
        return ctx.Render<FormBox>(p => p
            .Add(form => form.OnSubmit, onSubmit)
            .Add(form => form.ChildContent, fields));
    }

    [Test]
    public void TheForm_IsARealForm_WithASubmitButton()
    {
        using var ctx = new BunitContext();

        var cut = Render(ctx, () => { });

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("form.form-box"), Has.Count.EqualTo(1));
            Assert.That(cut.Find("form button").GetAttribute("type"), Is.EqualTo("submit"));
            Assert.That(cut.Find("form button").TextContent, Is.EqualTo("Sign in"));
        });
    }

    [Test]
    public void SendingTheForm_TellsThePage()
    {
        using var ctx = new BunitContext();
        int sent = 0;
        var cut = Render(ctx, () => sent++);

        cut.Find("form").Submit();

        Assert.That(sent, Is.EqualTo(1));
    }

    [Test]
    public void TheLinks_AreEachAWayOn_InTheirOrder()
    {
        using var ctx = new BunitContext();
        IReadOnlyList<FormLink> links = [new("Forgot?", "forgot-password"), new("Register", "register")];

        var cut = ctx.Render<FormLinks>(p => p.Add(row => row.Links, links));

        Assert.That(cut.FindAll(".form-links a").Select(a => (a.TextContent, a.GetAttribute("href"))),
            Is.EqualTo(new[] { ("Forgot?", "forgot-password"), ("Register", "register") }));
    }

    [Test]
    public void ANotice_SaysWhatWentWrong_AsAnAlert()
    {
        using var ctx = new BunitContext();
        IReadOnlyList<string> details = ["Too short"];

        var cut = ctx.Render<FormNotice>(p => p
            .Add(notice => notice.Message, "Not saved")
            .Add(notice => notice.Details, details)
            .Add(notice => notice.IsError, true));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".form-notice.is-error").GetAttribute("role"), Is.EqualTo("alert"));
            Assert.That(cut.Find(".form-notice li").TextContent, Is.EqualTo("Too short"));
        });
    }

    [Test]
    public void NothingToSay_DrawsNothing()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<FormNotice>();

        Assert.That(cut.FindAll(".form-notice"), Is.Empty);
    }

    [Test]
    public void ABusyButton_CantBePressed()
    {
        using var ctx = new BunitContext();

        var cut = Render(ctx, () => { }, busy: true);

        Assert.That(cut.Find("form button").HasAttribute("disabled"), Is.True);
    }
}
