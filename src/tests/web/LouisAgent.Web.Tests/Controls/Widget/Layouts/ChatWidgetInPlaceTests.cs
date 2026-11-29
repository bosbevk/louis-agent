using LouisAgent.Web.Controls.Widget;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Controls.Widget.Layouts;

/// <summary>
/// The in-place layout (F185.2 step 2, Louis's pick "A fourth layout, InPlace"): the widget as the open panel in the
/// box its page gave it, always there, with no round button, no minimise or maximise and no close, since there is
/// nothing to fold it to.
/// </summary>
public class ChatWidgetInPlaceTests
{
    /// <summary>A context with what the widget asks for, over the stub API.</summary>
    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var settings = new ChatSettings();
        var api = FixtureApi.Client(settings, out _);
        ctx.Services.AddSingleton(settings);
        ctx.Services.AddSingleton(api);
        ctx.Services.AddSingleton(new CurrencyState(api, ctx.JSInterop.JSRuntime));
        ctx.Services.AddSingleton(new ChatText());
        return ctx;
    }

    /// <summary>The widget, in place, with the framework's guide's words.</summary>
    private static IRenderedComponent<ChatWidget> InPlace(BunitContext ctx) =>
        ctx.Render<ChatWidget>(parameters => parameters
            .Add(widget => widget.Title, "Ask the guide")
            .Add(widget => widget.Greeting, "Ask me anything about this framework.")
            .Add(widget => widget.Placeholder, "Your question…")
            .Add(widget => widget.Layout, WidgetLayout.InPlace));

    /// <summary>In place, it is the open panel at once, with no button of any kind to fold or size it.</summary>
    [Test]
    public void InPlace_ItIsTheOpenPanel_WithNoRoundButtonAndNoWindowButtons()
    {
        using var ctx = Context();

        var cut = InPlace(ctx);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".chat-widget").ClassList, Is.SupersetOf(new[] { "is-in-place", "is-open" }));
            Assert.That(cut.Find(".widget-panel").ClassList, Does.Contain("is-in-place"));
            Assert.That(cut.FindAll("button.widget-button"), Is.Empty);
            Assert.That(cut.FindAll(".window-tool"), Is.Empty);
            Assert.That(cut.FindAll(".widget-close"), Is.Empty);
            Assert.That(cut.FindAll("#composer-input"), Has.Count.EqualTo(1));
        });
    }

    /// <summary>The in-place widget's markup, pinned to a golden file.</summary>
    [Test]
    public void InPlace_ItsMarkupIsPinned() =>
        Snapshots.Match("Controls/Widget/Layouts/ChatWidget.in-place.html", InPlace(Context()).Markup);
}
