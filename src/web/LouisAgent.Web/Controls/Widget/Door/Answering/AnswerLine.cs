namespace LouisAgent.Web.Controls.Widget.Door.Answering;

/// <summary>
/// The widgets of one guide in line to answer: the one at the top answers the door's questions and the guide's page
/// moves, and only it. The first widget answers, as a lone one always has. One that takes over goes on top, and one
/// that lets go steps to the back, answering or not, so the one before it that is still in view answers again. A
/// widget that comes later waits just behind the one answering, so when that one goes, as the site's widget does on
/// a page change, the newer one answers next. A take-over also folds the guide, and that fold is kept here, past a
/// page change, until the guide is opened again or its own page move carries the widget that answered out of sight.
/// </summary>
/// <remarks>
/// Mediator (Gang of Four), on Microsoft's in-memory state container, a small answering coordinator the kept guide
/// holds: the widgets never ask each other who answers, they each hold their own
/// <see cref="Answerer"/> and the line decides between them. Each place is its own object, so a widget that goes
/// takes out only its own place: an old widget can never let a newer one go, as a lookup by the identity could.
/// Without it, every widget hears the same door and the same runner, and a question would go once per widget.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/mediator">Mediator (Refactoring.Guru)</seealso>
/// <seealso href="https://learn.microsoft.com/en-us/aspnet/core/blazor/state-management/?view=aspnetcore-10.0">In-memory state container (Microsoft)</seealso>
internal sealed class AnswerLine
{
    /// <summary>The places in line, the one that answers last.</summary>
    private readonly List<Answerer> _places = [];

    /// <summary>
    /// Tells every place in line that another one answers now, or that something they all draw has changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>Has every widget of the guide draw again, when what they share has changed.</summary>
    public void Redraw() => Changed?.Invoke();

    /// <summary>The place that answers now; none while no widget is here.</summary>
    public Answerer? Answering => _places.Count > 0 ? _places[^1] : null;

    /// <summary>A new place: the first answers, a later one waits just behind the one answering.</summary>
    public void Join(Answerer place) => Change(() => _places.Insert(Math.Max(_places.Count - 1, 0), place));

    /// <summary>
    /// Whether the guide stands folded: one widget took the answering over, so the others fold to a button, and they
    /// stay folded after it lets go, until one of them is opened.
    /// </summary>
    public bool Folded { get; private set; }

    /// <summary>A place takes the answering over, and folds the others.</summary>
    public void Take(Answerer place) => Change(() =>
    {
        _places.Remove(place);
        _places.Add(place);
        Folded = true;
    });

    /// <summary>A widget of the guide was opened, and the fold is let go.</summary>
    public void Unfold() => Change(() => Folded = false);

    /// <summary>Tells the kept guide to open: its answer went where the widget that gave it can't be seen.</summary>
    public event Action? Followed;

    /// <summary>
    /// The guide's own page move carried the widget that answered out of sight. A guide that widget had folded is
    /// asked to open, so its answer goes with the visitor; one that was not folded is already as the site placed it.
    /// </summary>
    public void Follow()
    {
        if (Folded) Followed?.Invoke();
    }

    /// <summary>
    /// A place left the screen and steps to the back of the line, whether it answers or only waits. So the line keeps
    /// the places still in view ahead of those gone from it: when the one answering lets go, the place that took over
    /// most recently and is still in view answers, and when none is, the site's widget does.
    /// </summary>
    public void LetGo(Answerer place) => Change(() =>
    {
        _places.Remove(place);
        _places.Insert(0, place);
    });

    /// <summary>A place leaves the line, and only that place.</summary>
    public void Leave(Answerer place) => Change(() => _places.Remove(place));

    /// <summary>
    /// Makes a change to the line, and tells the places only when another one answers or the fold comes or goes.
    /// </summary>
    private void Change(Action change)
    {
        var answering = Answering;
        bool folded = Folded;
        change();
        if (!ReferenceEquals(Answering, answering) || Folded != folded) Changed?.Invoke();
    }
}
