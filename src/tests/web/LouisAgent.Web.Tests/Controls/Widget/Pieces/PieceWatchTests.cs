using LouisAgent.Web.Controls.Widget.Pieces;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Tests.Controls.Widget.Pieces;

/// <summary>
/// The pieces of a page carry the design's tag while the guide is there. The watch hands its module the site's
/// three words, one for each state a piece is in, and hands back its ticket when it goes.
/// </summary>
public class PieceWatchTests
{
    /// <summary>
    /// The module is told to ask, to say you picked it, and to say the agent shows it, in the site's words.
    /// </summary>
    [Test]
    public void TheWatch_HandsTheModuleTheTagsWords()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var text = new ChatText();
        ctx.Services.AddSingleton(text);
        var module = ctx.JSInterop.SetupModule(FrameworkScripts.PieceWatch);

        ctx.Render<PieceWatch>();

        var watch = module.Invocations.Single(call => call.Identifier == "watch");
        Assert.That(watch.Arguments[1], Is.EqualTo(new PieceTags(text.PieceAsk, text.PiecePicked, text.PieceShown)));
        Assert.That(new[] { text.PieceAsk, text.PiecePicked, text.PieceShown },
            Is.EqualTo(new[] { "Ask about this", "You picked this", "Agent shows this" }));
    }

    /// <summary>
    /// A page can hold two widgets of one guide, each with its own watch. One that goes hands back only its own
    /// ticket, so the module keeps listening for the other.
    /// </summary>
    [Test]
    public async Task TheWatchGoes_AndHandsBackItsOwnTicket()
    {
        const int ticket = 7;
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new ChatText());
        var module = ctx.JSInterop.SetupModule(FrameworkScripts.PieceWatch);
        module.Setup<int>("watch", _ => true).SetResult(ticket);
        var cut = ctx.Render<PieceWatch>();

        await cut.Instance.DisposeAsync();

        var unwatch = module.Invocations.Single(call => call.Identifier == "unwatch");
        Assert.That(unwatch.Arguments, Is.EqualTo(new object[] { ticket }));
    }

    /// <summary>
    /// A watch can go while its start is still on its way to the page. It waits for the ticket that comes and hands
    /// that one back, so the module is not left telling a widget that is gone.
    /// </summary>
    [Test]
    public async Task TheWatchGoesWhileItIsStillStarting_AndHandsBackTheTicketThatComes()
    {
        const int ticket = 7;
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new ChatText());
        var module = ctx.JSInterop.SetupModule(FrameworkScripts.PieceWatch);
        var start = module.Setup<int>("watch", _ => true);
        var cut = ctx.Render<PieceWatch>();

        var going = cut.Instance.DisposeAsync().AsTask();
        start.SetResult(ticket);
        await going;

        var unwatch = module.Invocations.Single(call => call.Identifier == "unwatch");
        Assert.That(unwatch.Arguments, Is.EqualTo(new object[] { ticket }));
    }

    /// <summary>
    /// The browser can be gone before the start comes back. Then there is no ticket and nothing to hand back, and
    /// the watch goes quietly.
    /// </summary>
    [Test]
    public async Task TheBrowserGoesWhileTheWatchIsStarting_AndNothingIsHandedBack()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new ChatText());
        var module = ctx.JSInterop.SetupModule(FrameworkScripts.PieceWatch);
        var start = module.Setup<int>("watch", _ => true);
        var cut = ctx.Render<PieceWatch>();

        var going = cut.Instance.DisposeAsync().AsTask();
        start.SetException(new JSDisconnectedException("The browser is gone."));

        Assert.That(async () => await going, Throws.Nothing);
        Assert.That(module.Invocations.Where(call => call.Identifier == "unwatch"), Is.Empty);
    }

    /// <summary>A click away from the pieces lets the pick go. The module says so, and the widget hears it.</summary>
    [Test]
    public async Task AClickAway_LetsThePickGo()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(new ChatText());
        ctx.JSInterop.SetupModule(FrameworkScripts.PieceWatch);
        bool letGo = false;
        var cut = ctx.Render<PieceWatch>(p => p.Add(w => w.LetGo, () => letGo = true));

        await cut.InvokeAsync(() => cut.Instance.LetGoAsync());

        Assert.That(letGo, Is.True);
    }
}
