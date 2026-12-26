using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Widget.Door.Answering;

namespace LouisAgent.Web.Controls.Widget.Door;

/// <summary>
/// What a guide in the corner is doing, kept apart from the widget that draws it: its runner, with the chat, the
/// session and an answer still streaming, whether its panel is open and how big, and the page its last message came
/// from. A widget the next layout builds takes it over, so the talk carries on. Two widgets can draw it at once, the
/// site's own and one in a place its page gives it, and it remembers which of them answers now, and that the site's
/// own stands folded to its button since the one in place took over. When the guide's own page move takes the one in
/// place out of sight, it opens, so the answer goes with the visitor.
/// </summary>
/// <remarks>
/// <para>
/// Memento (Gang of Four): the state outlives the component that holds it, since a move between two layouts throws
/// the widget away and builds another, even mid-answer. A site has one guide; the frames place their corners each
/// their own way, so the state moves between them instead of the guide.
/// </para>
/// <para>
/// The talk stays here, and who answers it is the line's: every widget of the guide hears the same door and the same
/// runner, so without one place that says which of them answers, a button's question would go twice and the guide
/// would move the page twice. <see cref="Join"/> gives each widget its own <see cref="Answerer"/>, so a widget only
/// ever lets its own place go.
/// </para>
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/memento">Memento (Refactoring.Guru)</seealso>
public sealed class KeptGuide
{
    /// <summary>A guide that opens when its line says its answer went where its widget can't be seen.</summary>
    public KeptGuide() => _line.Followed += Unfold;

    /// <summary>The runner of its talk; the first widget builds it, every later one takes it over.</summary>
    public ChatRunner? Runner { get; set; }

    /// <summary>Whether its panel was opened, folded or not.</summary>
    private bool _open;

    /// <summary>
    /// Whether its panel is open: never while it stands folded, whatever the door opened meanwhile, and opening it
    /// lets the fold go.
    /// </summary>
    public bool Open
    {
        get => _open && !Folded;
        set
        {
            _open = value;
            if (value) _line.Unfold();
        }
    }

    /// <summary>
    /// Whether its widgets that fold stand as the corner's button, since one in place took the answering over; it
    /// lasts after that one lets go, until the guide is opened again or follows its own page move.
    /// </summary>
    public bool Folded => _line.Folded;

    /// <summary>How big its panel is.</summary>
    public ChatWindowSize Size { get; set; }

    /// <summary>
    /// Opens its panel, and brings one folded to its head back to its normal size, so an answer is never hidden; one
    /// made large stays large.
    /// </summary>
    public void Unfold()
    {
        Open = true;
        if (Size == ChatWindowSize.Minimised) Size = ChatWindowSize.Normal;
    }

    /// <summary>The widgets drawing this guide, in line to answer.</summary>
    private readonly AnswerLine _line = new();

    /// <summary>
    /// A widget comes to this guide, once its runner is built: it gets its own place in line, which hands it the
    /// door's questions and the guide's page moves only while it answers, and tells it when another one answers. The
    /// first widget answers, as a lone one always has; one that comes later answers when the one answering goes.
    /// </summary>
    public Answerer Join(GuideDoor? door, Action<string?> asked, Action<Block> moved, Action changed) =>
        new(_line, Runner ?? throw new InvalidOperationException(nameof(Runner)), door, asked, moved, changed);

    /// <summary>The piece of the page the visitor selected, as it was set.</summary>
    private PageArea? _piece;

    /// <summary>
    /// The piece of the page the visitor selected, which every message carries until it is let go. It is the guide's
    /// and not one widget's, so each widget draws again when it changes and the chip stands where the visitor is.
    /// </summary>
    public PageArea? Piece
    {
        get => _piece;
        set
        {
            _piece = value;
            _line.Redraw();
        }
    }

    /// <summary>The page the last message was sent with, whatever became of it.</summary>
    private string? _pageSentFor;

    /// <summary>
    /// The page its talk has read, so a page's words go once: none before the talk has a session, and none after a
    /// message the API refused, whose page never arrived.
    /// </summary>
    public string? PageSentFor
    {
        get => Runner?.Chat is { Refused: null } ? _pageSentFor : null;
        set => _pageSentFor = value;
    }

    /// <summary>Leaves a full talk for a new one, which the visitor's next message opens.</summary>
    public Task StartNewChatAsync() => Runner?.StartNewChatAsync() ?? Task.CompletedTask;

    /// <summary>
    /// The visitor's last question, when the server has let the talk's session go, after hours idle or a restart;
    /// none while the talk goes on. Asking lets the old talk go, so the question can be asked again in a new one with
    /// the page's words once more, and the guide never stands there taking no more messages. A talk gone on its very
    /// first question is left as it is, with its notice: a new session that is gone at once would only be gone again.
    /// </summary>
    public string? QuestionToAskAgain()
    {
        if (Runner?.Chat is not { Ended: true, Turns: [_, .., { UserText: var question }] }) return null;

        Runner.Chat = null;
        return question;
    }
}
