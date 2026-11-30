using LouisAgent.Web.Chats;

namespace LouisAgent.Web.Controls.Widget.Door.Answering;

/// <summary>
/// One widget's place among the widgets of a guide. It hears the door's questions and the guide's page moves for its
/// widget, and hands them on only while its widget is the one that answers. When the widget goes, its place leaves
/// the line and stops listening, so nothing it heard reaches a widget that is gone. When the guide's own page move is
/// what takes its widget out of sight, it tells the line, so the guide follows the visitor with its answer.
/// </summary>
/// <remarks>
/// The Mediator's colleague: <see cref="AnswerLine"/> decides, this object listens and asks it. A widget holds its
/// own, which is why a widget going can only ever take out its own place.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/mediator">Mediator (Refactoring.Guru)</seealso>
public sealed class Answerer : IDisposable
{
    private readonly AnswerLine _line;
    private readonly ChatRunner _runner;
    private readonly GuideDoor? _door;
    private readonly Action<string?> _asked;
    private readonly Action<Block> _moved;
    private readonly Action _changed;

    /// <summary>Whether its widget has gone, so going twice does nothing.</summary>
    private bool _gone;

    /// <summary>Puts a new widget in line, hearing the door and the guide's runner for it.</summary>
    internal Answerer(AnswerLine line, ChatRunner runner, GuideDoor? door, Action<string?> asked,
        Action<Block> moved, Action changed)
    {
        _line = line;
        _runner = runner;
        _door = door;
        _asked = asked;
        _moved = moved;
        _changed = changed;

        // It joins before it hears who answers: a widget being built draws itself anyway, so a lone one draws as
        // before.
        _runner.ToolCalled += OnToolCalled;
        if (_door is not null) _door.Asked += OnAsked;
        _line.Join(this);
        _line.Changed += _changed;
    }

    /// <summary>Whether its widget is the one that answers now.</summary>
    public bool Answers => ReferenceEquals(_line.Answering, this);

    /// <summary>Its widget takes the answering over; once gone, a late call from its watch changes nothing.</summary>
    public void Take()
    {
        if (!_gone) _line.Take(this);
    }

    /// <summary>
    /// Its widget left the screen and steps to the back of the line, so a place still in view answers before it; a
    /// gone one has left. An answer that carried it off is followed.
    /// </summary>
    public void LetGo()
    {
        if (_gone) return;

        var carriedOffBy = AnswerThatCarriesItOff;
        _line.LetGo(this);
        Follow(carriedOffBy);
    }

    /// <summary>
    /// Its widget goes: it stops listening first, then leaves the line, so another widget answers. An answer that
    /// took the visitor to another page, and its widget with it, is followed there.
    /// </summary>
    public void Dispose()
    {
        if (_gone) return;

        var carriedOffBy = AnswerThatCarriesItOff;
        _gone = true;
        _runner.ToolCalled -= OnToolCalled;
        if (_door is not null) _door.Asked -= OnAsked;
        _line.Changed -= _changed;
        _line.Leave(this);
        Follow(carriedOffBy);
    }

    /// <summary>The answer the guide followed last, so one answer opens the guide once.</summary>
    private Turn? _followed;

    /// <summary>
    /// The answer whose page move takes its widget out of sight, when that is what is happening: its widget is the
    /// one that answers, and the guide's last answer showed a place and has not been followed yet. A widget the
    /// visitor scrolls away from themselves has none.
    /// </summary>
    private Turn? AnswerThatCarriesItOff =>
        Answers && _runner.Chat?.Turns is [.., { ShowedAPlace: true } answer] && !ReferenceEquals(answer, _followed)
            ? answer
            : null;

    /// <summary>
    /// Follows the answer that carried its widget off, once: the line opens a guide it had folded, so the answer is
    /// in front of the visitor where the page went.
    /// </summary>
    private void Follow(Turn? carriedOffBy)
    {
        if (carriedOffBy is null) return;

        _followed = carriedOffBy;
        _line.Follow();
    }

    /// <summary>
    /// Its widget heard a question for the guide that came from the page and not through the door, such as a pick.
    /// The widget that answers now takes it, which may be another one, so the answer comes up where the visitor is.
    /// </summary>
    public void Ask(string question) => _line.Answering?._asked(question);

    /// <summary>A button asked the guide: its widget takes it only while it answers.</summary>
    private void OnAsked(string? question)
    {
        if (Answers) _asked(question);
    }

    /// <summary>The guide called a tool, a page move among them: its widget makes it only while it answers.</summary>
    private void OnToolCalled(Block block)
    {
        if (Answers) _moved(block);
    }
}
