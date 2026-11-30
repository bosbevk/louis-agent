using Jint;
using Jint.Native;

namespace LouisAgent.Web.Tests.Components.Chat;

/// <summary>
/// A message list with only what its scrolling script touches: how tall its turns are together, how much of them
/// its box shows, and where the last answer starts and whether it ends in choice cards. A test scrolls it to its end
/// once and reads back where it stopped.
/// </summary>
/// <remarks>
/// A Test Double, a fake. The script runs as it ships in a real JavaScript engine, and only the list is a stand-in.
/// It keeps a browser's one rule that matters here: a list can't be scrolled past its end, so asking for more stops
/// at the end.
/// </remarks>
internal sealed class ScrolledList(int height, int box)
{
    /// <summary>The list's own module, beside the component.</summary>
    private static readonly string ScriptPath = Path.Combine(TestPaths.RepoRoot,
        "src/web/LouisAgent.Web/Components/Chat/MessageList.razor.js");

    /// <summary>
    /// The list as the script sees it, made in the engine so its scroll place can refuse a value past the end. The
    /// box's own top is the page's top, so an answer's place on the page is its place in the list less the scroll.
    /// </summary>
    private const string ListInTheEngine = """
        (height, box, answerStart, cards) => {
            let scrolled = 0;
            const answer = answerStart < 0 ? null : {
                querySelector: () => cards ? {} : null,
                getBoundingClientRect: () => ({ top: answerStart - scrolled }),
            };
            return {
                dataset: {},
                scrollHeight: height,
                clientHeight: box,
                get scrollTop() { return scrolled; },
                set scrollTop(value) { scrolled = Math.max(0, Math.min(value, height - box)); },
                addEventListener: () => { },
                getBoundingClientRect: () => ({ top: 0 }),
                querySelector: () => answer,
            };
        }
        """;

    /// <summary>Where the last answer starts in the list, or below zero while the list has no turn.</summary>
    public int AnswerStart { get; init; } = -1;

    /// <summary>Whether the last answer ends in choice cards.</summary>
    public bool EndsInCards { get; init; }

    /// <summary>The list's last place a reader can scroll to.</summary>
    public int End => height - box;

    /// <summary>Scrolls the list to its end as a new turn does, and says where it stopped.</summary>
    public int ScrollToEnd()
    {
        using var engine = new Engine();
        engine.Modules.Add("message-list", File.ReadAllText(ScriptPath));
        var module = engine.Modules.Import("message-list");

        var list = engine.Invoke(engine.Evaluate(ListInTheEngine), height, box, AnswerStart, EndsInCards);
        engine.Invoke(module.Get("scrollToBottom"), list, true);

        return (int)list.AsObject().Get("scrollTop").AsNumber();
    }
}
