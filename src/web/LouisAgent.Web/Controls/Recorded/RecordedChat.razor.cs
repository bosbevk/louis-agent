using System.Net.Http;
using LouisAgent.SessionStream;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Replay;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;
using ChatModel = LouisAgent.Web.Chats.Chat;

namespace LouisAgent.Web.Controls.Recorded;

/// <summary>
/// Plays a recorded session in the chat's own view (F120): a site hands over its turns, each a question and where its
/// recording is (F128.2: a conversation of several), and a visitor watches the agent think, call its tools and answer,
/// as it did, without a model running. When it's over the site's ending shows (an offer, a link), with a button to
/// play it again.
/// </summary>
/// <remarks>
/// A recording is the stream the API sent, saved as a file, so this reads it with the same reader and folds it with the
/// same <see cref="TurnStream"/> as a live chat: what a visitor sees is exactly what the agent's own chat drew. The
/// waits come from <see cref="RecordingPace"/> and the loop from <see cref="TurnReplay"/>, both plain classes with
/// their own tests; this component only fetches, holds the chat and draws.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
public partial class RecordedChat : IDisposable
{
    private ChatModel _chat = new() { SessionId = "recorded" };
    private readonly Dictionary<string, List<SessionEvent>> _recordings = [];
    private CancellationTokenSource? _stop;
    private bool _playing;
    private bool _ended;

    [Inject] private HttpClient Http { get; set; } = null!;

    /// <summary>The conversation's turns, in order: each question and its recording.</summary>
    [Parameter]
    public IReadOnlyList<RecordedTurn> Turns { get; set; } = [];

    /// <summary>Whether the agent's work shows (its thinking and tool calls); off, a customer's view.</summary>
    [Parameter]
    public bool ShowWork { get; set; } = true;

    /// <summary>The window's title line.</summary>
    [Parameter]
    public string Title { get; set; } = "";

    /// <summary>What the play-again button says.</summary>
    [Parameter]
    public string PlayAgain { get; set; } = "";

    /// <summary>When it starts playing: on its own, or only when asked (F160).</summary>
    [Parameter]
    public RecordedStart Start { get; set; }

    /// <summary>What the Play button says while the talk waits to be started.</summary>
    [Parameter]
    public string Play { get; set; } = "";

    /// <summary>
    /// The window's place on the page, which the guide shows it by (F160): its first turn is the place, the later ones
    /// its turns after it; none when it isn't a place of its own.
    /// </summary>
    [Parameter]
    public string? Place { get; set; }

    /// <summary>What the button says that plays the rest, once the play has stopped after a turn.</summary>
    [Parameter]
    public string PlayOn { get; set; } = "";

    /// <summary>How fast it plays: 1 as recorded, 0 for no waits at all.</summary>
    [Parameter]
    public double Pace { get; set; } = 1;

    /// <summary>The currency the bill shows in, as the live chat's does; none shows the ledger's own dollars.</summary>
    [Parameter]
    public CurrencyChoice? Currency { get; set; }

    /// <summary>What shows when the play is over: the site's offer.</summary>
    [Parameter]
    public RenderFragment? Ending { get; set; }

    /// <summary>
    /// The words of a way to try the agent live once the play is over, drawn as the theme's main button; none
    /// draws no button.
    /// </summary>
    [Parameter]
    public string? TryIt { get; set; }

    /// <summary>Told when the visitor presses the way to try the agent live.</summary>
    [Parameter]
    public EventCallback Tried { get; set; }

    /// <summary>
    /// How long a turn waits after the one before, in milliseconds, as a person reads the answer and types (F127.1,
    /// Louis: "slow it down like realtime"); none by default.
    /// </summary>
    [Parameter]
    public int TurnGap { get; set; }

    /// <summary>
    /// Told as each turn starts, by its number from one (F127.1): a showroom's cues light in step with it.
    /// </summary>
    [Parameter]
    public EventCallback<int> TurnStarted { get; set; }

    /// <summary>
    /// Told of each tool call as it plays, the moment it starts (F127.1): a showroom's mock website goes where its
    /// agent's ShowPage call says, as the guide's widget does live.
    /// </summary>
    [Parameter]
    public EventCallback<Block> ToolCalled { get; set; }

    /// <summary>
    /// While on, the play waits where it is (F134.4), and goes on from there once let go: a showroom's demo waits while
    /// the guide talks.
    /// </summary>
    [Parameter]
    public bool Hold { get; set; }

    /// <summary>What the play waits on while it is held; none while it plays.</summary>
    private TaskCompletionSource? _held;

    /// <summary>A hold put on starts the wait; a hold let go ends it, and the play goes on.</summary>
    protected override void OnParametersSet()
    {
        if (Hold)
        {
            _held ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return;
        }

        _held?.TrySetResult();
        _held = null;
    }

    /// <summary>Done at once while the play is not held; else once it is let go.</summary>
    private Task WhileHeld() => _held?.Task ?? Task.CompletedTask;

    /// <summary>
    /// Started when asked, the first question waits in the window, so the visitor sees what is to come.
    /// </summary>
    protected override void OnInitialized()
    {
        if (Start != RecordedStart.WhenAsked || Turns.Count == 0) return;
        _chat.Turns.Add(new Turn { UserText = Turns[0].Question });
    }

    /// <summary>Starts playing once the window is on the page, unless it waits to be asked.</summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender && Start == RecordedStart.OnItsOwn) await PlayFromStartAsync();
    }

    /// <summary>
    /// The turn the play stopped after, by its number from one; none while it plays, waits or is over.
    /// </summary>
    private int _stoppedAfter;

    /// <summary>Whether the talk waits to be asked to play: it starts when asked, and hasn't played yet.</summary>
    private bool Waiting => Start == RecordedStart.WhenAsked && !_playing && !_ended && _stoppedAfter == 0;

    /// <summary>Whether the play stopped after a turn, the rest still to come.</summary>
    private bool Stopped => !_playing && _stoppedAfter > 0;

    /// <summary>Plays the conversation from the start, as the Play and play-again buttons ask.</summary>
    private Task PlayFromStartAsync() => PlayFromAsync(1);

    /// <summary>Plays the rest, from the turn after the one it stopped after, as Play on asks.</summary>
    private Task PlayOnAsync() => PlayFromAsync(_stoppedAfter + 1);

    /// <summary>
    /// Plays the conversation from a turn, by its number from one (F127.1, Louis: "this should be clickable so visitors
    /// can rewind"), to its end.
    /// </summary>
    public Task PlayFromAsync(int from) => PlayAsync(from, Turns.Count);

    /// <summary>
    /// Plays the conversation up to a turn, by its number from one, and stops after it with Play on (F160): the guide
    /// shows one turn at a time.
    /// </summary>
    public Task PlayTurnAsync(int turn) => PlayAsync(turn, turn);

    /// <summary>
    /// Plays from one turn to another into a fresh chat, one turn after another; a play already going stops first.
    /// The turns before the first show at once, each still told as it starts, so what keeps step beside the play (the
    /// cues, a mock website) catches up; the rest play at their pace. Played to the last turn, the ending shows;
    /// else the play stops with Play on.
    /// </summary>
    private async Task PlayAsync(int from, int to)
    {
        _stop?.Cancel();
        _stop = new CancellationTokenSource();
        var stop = _stop.Token;

        // A page that goes away, or a second play, stops this one where it is.
        try
        {
            // Held before it starts, the window keeps what it shows until the guide is done, rather than going blank.
            await WhileHeld().WaitAsync(stop);
            _chat = new ChatModel { SessionId = "recorded" };
            (_playing, _ended, _stoppedAfter) = (true, false, 0);
            StateHasChanged();

            // Each turn says it starts, so what follows the play (a showroom's cues) keeps step with it.
            for (int number = 1; number <= to; number++)
            {
                // A breath before the next question, as a person reads the answer and types; none while catching up.
                if (number > from && TurnGap > 0) await Task.Delay(TurnGap, stop);
                await WhileHeld().WaitAsync(stop);
                await TurnStarted.InvokeAsync(number);
                await PlayRecordingAsync(Turns[number - 1], number < from ? 0 : Pace, stop);
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }

        bool toTheEnd = to >= Turns.Count;
        (_playing, _ended, _stoppedAfter) = (false, toTheEnd, toTheEnd ? 0 : to);
        StateHasChanged();
    }

    /// <summary>
    /// Adds one turn's question to the chat and plays its recording into it at a pace, read once and kept.
    /// </summary>
    private async Task PlayRecordingAsync(RecordedTurn recorded, double pace, CancellationToken stop)
    {
        if (!_recordings.TryGetValue(recorded.Source, out var events))
            _recordings[recorded.Source] = events = await ReadAsync(recorded.Source, stop);

        var turn = new Turn { UserText = recorded.Question };
        _chat.Turns.Add(turn);
        StateHasChanged();
        await TurnReplay.PlayAsync(turn, RecordingPace.Steps(events, pace), () => _ = InvokeAsync(StateHasChanged),
            stop, call => _ = InvokeAsync(() => ToolCalled.InvokeAsync(call)), WhileHeld);
    }

    /// <summary>
    /// A recording's events; none when the site can't serve it, so its turn is the question alone.
    /// </summary>
    private async Task<List<SessionEvent>> ReadAsync(string source, CancellationToken stop)
    {
        var events = new List<SessionEvent>();
        try
        {
            using var response = await Http.GetAsync(source, HttpCompletionOption.ResponseHeadersRead, stop);
            if (!response.IsSuccessStatusCode) return events;

            await using var stream = await response.Content.ReadAsStreamAsync(stop);
            await foreach (var streamEvent in SessionStreamReader.ReadAsync(stream, stop)) events.Add(streamEvent);
        }
        // A recording that can't be fetched plays nothing.
        catch (HttpRequestException)
        {
        }

        return events;
    }

    /// <summary>Stops the play when the page goes away.</summary>
    public void Dispose()
    {
        _stop?.Cancel();
        _stop?.Dispose();
        GC.SuppressFinalize(this);
    }
}
