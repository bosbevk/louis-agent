using LouisAgent.Web.Access;
using LouisAgent.Web.Components.Arrival;
using LouisAgent.Web.Tests.Access;
using LouisAgent.Web.Text;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Components.Arrival;

/// <summary>
/// After somebody's home or company changes, whichever page they land on says once where they are now.
/// </summary>
public class ArrivalNoticeTests
{
    private const string Arrival = "You're now using Jelly Lighthouse Lodge.";

    [Test]
    public void TheWords_AreDrawn_AndTakeTheFocus()
    {
        var access = new ScriptedAccess(isGone: false, Arrival);
        using var ctx = Context(access);

        var cut = ctx.Render<ArrivalNotice>(parameters => parameters.Add(notice => notice.Class, "mt-3"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".notice.mt-3 span").Select(words => words.TextContent),
                Is.EqualTo(new[] { Arrival }));
            ctx.JSInterop.VerifyFocusAsyncInvoke();
            Assert.That(access.ArrivalsTaken, Is.EqualTo(1));
        });
    }

    [Test]
    public void WithNothingToSay_ItAsksOnce_AndDrawsNothing()
    {
        var access = new ScriptedAccess(isGone: false);
        using var ctx = Context(access);

        var cut = ctx.Render<ArrivalNotice>();

        Assert.Multiple(() =>
        {
            Assert.That(access.ArrivalsTaken, Is.EqualTo(1));
            Assert.That(cut.FindAll(".notice"), Is.Empty);
        });
    }

    [Test]
    public async Task Closed_ItGoes_AndTellsThePage()
    {
        using var ctx = Context(new ScriptedAccess(isGone: false, Arrival));
        int closed = 0;
        var cut = ctx.Render<ArrivalNotice>(parameters => parameters.Add(notice => notice.OnClose, () => closed++));

        await cut.Find(".notice button").ClickAsync();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".notice"), Is.Empty);
            Assert.That(closed, Is.EqualTo(1));
        });
    }

    [Test]
    public void TheClosingButton_IsNamedInTheSitesWords()
    {
        using var ctx = Context(new ScriptedAccess(isGone: false, Arrival));
        ctx.Services.AddSingleton(new ChatText { Close = "Shut it" });

        var cut = ctx.Render<ArrivalNotice>();

        Assert.That(cut.Find(".notice button").GetAttribute("aria-label"), Is.EqualTo("Shut it"));
    }

    private static BunitContext Context(ScriptedAccess access)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IAccountAccess>(access);
        return ctx;
    }
}
