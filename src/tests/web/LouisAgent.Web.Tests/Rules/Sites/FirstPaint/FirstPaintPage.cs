using Jint;
using Jint.Native;

namespace LouisAgent.Web.Tests.Rules.Sites.FirstPaint;

/// <summary>
/// A page with only what <c>first-paint.js</c> touches: its <c>&lt;html&gt;</c> with the attributes the site's file
/// wrote, the browser's remembered words, and the visitor's clock. A test paints it once and reads back what the
/// script left on the page and in the browser.
/// </summary>
/// <remarks>
/// A Test Double, a fake. The script runs as it ships in a real JavaScript engine, and only its world is a stand-in:
/// the page's root element, its storage and its clock. That is how a test can say what a visitor at 20:00 sees, which
/// reading the script as text never could.
/// </remarks>
internal sealed class FirstPaintPage
{
    /// <summary>The script every site lists in its head.</summary>
    private static readonly string ScriptPath = Path.Combine(TestPaths.RepoRoot,
        "src/web/LouisAgent.Web/wwwroot/js/first-paint.js");

    /// <summary>The attributes on the page's <c>&lt;html&gt;</c>, as the file wrote them and the script left them.</summary>
    private readonly Dictionary<string, string> _attributes;

    /// <summary>What the browser remembers, under the words it keeps them by.</summary>
    private readonly Dictionary<string, string> _remembered;

    /// <summary>The words the script wrote into the browser's storage, in the order it wrote them.</summary>
    private readonly List<string> _kept = [];

    /// <summary>The moment the visitor's clock is held at.</summary>
    private readonly DateTimeOffset _now;

    /// <summary>A page whose file wrote these attributes, in a browser that remembers these words, at this moment.</summary>
    public FirstPaintPage(IReadOnlyDictionary<string, string> written, IReadOnlyDictionary<string, string> remembered,
        DateTimeOffset now)
    {
        _attributes = new Dictionary<string, string>(written);
        _remembered = new Dictionary<string, string>(remembered);
        _now = now;
    }

    /// <summary>The words the script wrote into the browser's storage.</summary>
    public IReadOnlyList<string> Kept => _kept;

    /// <summary>An attribute on the page's <c>&lt;html&gt;</c> after the paint, or nothing when it isn't there.</summary>
    public string? Attribute(string name) => _attributes.GetValueOrDefault(name);

    /// <summary>Runs the first paint against the page, once, as the browser would before drawing the body.</summary>
    public void Paint()
    {
        var engine = new Engine(options => options.TimeSystem = new HeldClock(_now));

        // The two names the script reaches for: the browser's storage, and the document with its root element.
        var document = new JsObject(engine);
        document.Set("documentElement", Root(engine));
        engine.SetValue("localStorage", Storage(engine));
        engine.SetValue("document", document);

        engine.Execute(File.ReadAllText(ScriptPath));
    }

    /// <summary>
    /// The page's <c>&lt;html&gt;</c>: its attributes are the page's, and its style, class list and data set take
    /// what the script writes without keeping it, since no test here asks about the sidebar or the motion.
    /// </summary>
    private JsObject Root(Engine engine)
    {
        var style = new JsObject(engine);
        style.Set("setProperty", JsValue.FromObject(engine, new Action<string, string>((_, _) => { })));
        var classList = new JsObject(engine);
        classList.Set("add", JsValue.FromObject(engine, new Action<string>(_ => { })));

        var root = new JsObject(engine);
        root.Set("getAttribute", JsValue.FromObject(engine, new Func<string, string?>(Attribute)));
        root.Set("setAttribute",
            JsValue.FromObject(engine, new Action<string, string>((name, value) => _attributes[name] = value)));
        root.Set("style", style);
        root.Set("classList", classList);
        root.Set("dataset", new JsObject(engine));
        return root;
    }

    /// <summary>
    /// The browser's storage: it answers from what is remembered, gives nothing for a word it doesn't hold, as a
    /// browser does, and notes every word the script writes.
    /// </summary>
    private JsObject Storage(Engine engine)
    {
        var storage = new JsObject(engine);
        storage.Set("getItem",
            JsValue.FromObject(engine, new Func<string, string?>(key => _remembered.GetValueOrDefault(key))));
        storage.Set("setItem", JsValue.FromObject(engine, new Action<string, string>(Keep)));
        return storage;
    }

    /// <summary>Keeps a word in the browser's storage, and notes that the script wrote it.</summary>
    private void Keep(string key, string value)
    {
        _remembered[key] = value;
        _kept.Add(key);
    }
}
