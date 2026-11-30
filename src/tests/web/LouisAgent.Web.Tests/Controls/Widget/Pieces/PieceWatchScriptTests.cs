using Jint;
using Jint.Native;

namespace LouisAgent.Web.Tests.Controls.Widget.Pieces;

/// <summary>
/// A page has one click listener for the pieces, however many widgets of a guide watch them. The newest widget is
/// the one told, and when a widget goes the page keeps listening for the ones that stay.
/// </summary>
/// <remarks>
/// The module runs as it ships, in a real JavaScript engine. Only the page is a stand-in, a fake with what the
/// module touches: the listeners it sets, a piece that can be clicked, and widgets that write down what they hear.
/// </remarks>
public class PieceWatchScriptTests
{
    /// <summary>The watch's own module, beside its component.</summary>
    private static readonly string ScriptPath = Path.Combine(TestPaths.RepoRoot,
        "src/web/LouisAgent.Web/Controls/Widget/Pieces/PieceWatch.razor.js");

    /// <summary>
    /// The page as the module sees it: a document that keeps the listeners it is given, one piece a click lands on,
    /// and widgets that write down each call under their name.
    /// </summary>
    private const string PageInTheEngine = """
        globalThis.Element = function () { };
        globalThis.heard = [];
        globalThis.page = (() => {
            const handlers = {};
            const piece = {
                id: "we-host-it",
                selected: false,
                closest: (selector) => selector === "[data-piece][id]" ? piece : null,
                querySelector: () => null,
                append: () => { },
                setAttribute: (name) => { if (name === "data-selected") piece.selected = true; },
                removeAttribute: (name) => { if (name === "data-selected") piece.selected = false; },
            };
            globalThis.document = {
                addEventListener: (type, handler) => { handlers[type] = handler; },
                removeEventListener: (type, handler) => { if (handlers[type] === handler) delete handlers[type]; },
                querySelector: (selector) => selector.includes("data-selected") && piece.selected ? piece : null,
                querySelectorAll: () => piece.selected ? [piece] : [],
                createElement: () => ({ dataset: {}, setAttribute: () => { } }),
            };
            return {
                click: () => handlers.click?.({ target: piece, preventDefault: () => { } }),
                widget: (name) => ({ invokeMethodAsync: (method, id) => heard.push(`${name} ${method} ${id}`) }),
            };
        })();
        """;

    /// <summary>The module on a fresh page, with nothing watching yet.</summary>
    private static (Engine Engine, JsValue Watch, JsValue Unwatch) Page()
    {
        var engine = new Engine();
        engine.Evaluate(PageInTheEngine);
        engine.Modules.Add("piece-watch", File.ReadAllText(ScriptPath));
        var module = engine.Modules.Import("piece-watch");
        return (engine, module.Get("watch"), module.Get("unwatch"));
    }

    /// <summary>A widget starts watching, under its name, and its ticket comes back.</summary>
    private static JsValue Watching(Engine engine, JsValue watch, string name) =>
        engine.Invoke(watch, engine.Evaluate($"page.widget('{name}')"), JsValue.Null);

    /// <summary>The visitor clicks the piece, and the test reads what each widget heard, in order.</summary>
    private static string[] HeardAfterAClick(Engine engine)
    {
        engine.Evaluate("page.click()");
        return engine.Evaluate("heard").AsArray().Select(call => call.AsString()).ToArray();
    }

    /// <summary>Two widgets watch one page, and a click is told once, to the newest.</summary>
    [Test]
    public void TwoWidgetsWatch_AClickIsToldOnce_ToTheNewest()
    {
        var (engine, watch, _) = Page();
        using var page = engine;
        Watching(engine, watch, "site");
        Watching(engine, watch, "place");

        Assert.That(HeardAfterAClick(engine), Is.EqualTo(new[] { "place Pick we-host-it" }));
    }

    /// <summary>The newest widget goes, and the one that stays hears the next click.</summary>
    [Test]
    public void TheNewestWidgetGoes_TheOneThatStaysHears()
    {
        var (engine, watch, unwatch) = Page();
        using var page = engine;
        Watching(engine, watch, "site");
        var place = Watching(engine, watch, "place");

        engine.Invoke(unwatch, place);

        Assert.That(HeardAfterAClick(engine), Is.EqualTo(new[] { "site Pick we-host-it" }));
    }

    /// <summary>An older widget goes, and the newest still hears.</summary>
    [Test]
    public void AnOlderWidgetGoes_TheNewestStillHears()
    {
        var (engine, watch, unwatch) = Page();
        using var page = engine;
        var site = Watching(engine, watch, "site");
        Watching(engine, watch, "place");

        engine.Invoke(unwatch, site);

        Assert.That(HeardAfterAClick(engine), Is.EqualTo(new[] { "place Pick we-host-it" }));
    }

    /// <summary>The last widget goes, and the page is no longer listened to.</summary>
    [Test]
    public void TheLastWidgetGoes_NothingListens()
    {
        var (engine, watch, unwatch) = Page();
        using var page = engine;
        var site = Watching(engine, watch, "site");
        var place = Watching(engine, watch, "place");

        engine.Invoke(unwatch, place);
        engine.Invoke(unwatch, site);

        Assert.That(HeardAfterAClick(engine), Is.Empty);
    }
}
