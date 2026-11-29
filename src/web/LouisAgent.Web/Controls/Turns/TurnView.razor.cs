using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Controls.Turns;

/// <summary>One turn as the chat shows it: the message, the answer and their actions.</summary>
public partial class TurnView : IAsyncDisposable
{
    private JsModule? _code;

    /// <summary>The turn's own module, beside it (CL31): the code blocks' highlighting.</summary>
    private JsModule Code => _code ??= new JsModule(JS, FrameworkScripts.TurnView);

    [Parameter, EditorRequired] public Turn Turn { get; set; } = default!;
    [Parameter] public bool Streaming { get; set; }

    /// <summary>
    /// The visitor closed the budget's warning (F7.2): the turn draws once more without it, finished or not. It isn't
    /// saved, so a reload shows it again, as it shows the turn's error (Louis's pick, over saving it with the chat
    /// through the chat's runner and over a warning with no close).
    /// </summary>
    private void PutWarningAway()
    {
        Turn.Warning = null;
        // A finished turn keeps what it drew (ShouldRender), so it is let draw this once.
        _shouldRender = true;
    }

    /// <summary>
    /// What a tap on Go on does, when the chat may go on past its budget (F7.3): the page's runner carries the answer
    /// on. A chat that wires none still shows where its ask stands.
    /// </summary>
    [Parameter]
    public EventCallback<Turn> GoOn { get; set; }

    /// <summary>The visitor tapped Go on: the page is told which turn stopped.</summary>
    private Task GoOnAsync() => GoOn.InvokeAsync(Turn);

    /// <summary>A site's actions under the user's message, such as copy and edit; none by default.</summary>
    [Parameter]
    public RenderFragment<Turn>? UserActions { get; set; }

    /// <summary>A site's actions under a finished answer, such as copy and regenerate; none by default.</summary>
    [Parameter]
    public RenderFragment<Turn>? AnswerActions { get; set; }

    /// <summary>The currency costs are shown in (F14); a change re-draws finished turns too.</summary>
    [Parameter]
    public CurrencyChoice? Currency { get; set; }

    /// <summary>
    /// Whether the answer shows what it thought and the tools it called; off, its words alone (F128.1).
    /// </summary>
    [Parameter]
    public bool ShowWork { get; set; } = true;

    /// <summary>
    /// Whether a finished answer shows what it used and cost; off on a business's website, where a customer never
    /// sees tokens (F127.2).
    /// </summary>
    [Parameter]
    public bool ShowUsage { get; set; } = true;

    /// <summary>The visitor's message after this turn, once there is one: what the cards it offered fold to.</summary>
    [Parameter]
    public string? Answer { get; set; }

    /// <summary>What a click on a card this turn offered does with its label.</summary>
    [Parameter]
    public EventCallback<string> Chosen { get; set; }

    /// <summary>
    /// Whether the visitor's message is a bubble; not when a card before it already shows it (FX142).
    /// </summary>
    [Parameter]
    public bool ShowUserText { get; set; } = true;

    /// <summary>Whether the visitor's words are drawn as a bubble.</summary>
    private bool ShowsUserText => ShowUserText && Turn.UserText.Length > 0;

    /// <summary>
    /// Whether the visitor's side of the turn has anything to draw: their words or an attachment. A card's answer
    /// that draws no bubble leaves no empty frame either.
    /// </summary>
    private bool HasUserMessage => ShowsUserText || Turn.AttachmentNames.Count > 0;

    private Turn? _renderedTurn;
    private string? _renderedAnswer;
    private bool _wasStreaming;
    private bool _shouldRender = true;
    private CurrencyChoice? _renderedCurrency;
    private BudgetAskState? _renderedAsk;

    /// <summary>
    /// Finished turns don't change, so only the streaming one (and its final render) is redrawn; markdown isn't
    /// re-parsed for the whole conversation on every streamed word. A finished turn draws once more when the visitor
    /// answers it, so the cards it offered fold, and when its ask to go on past a budget has a new answer (F7.3).
    /// </summary>
    protected override void OnParametersSet()
    {
        _shouldRender = Streaming || _wasStreaming || !ReferenceEquals(Turn, _renderedTurn) ||
                        Currency != _renderedCurrency || Answer != _renderedAnswer || Turn.Ask != _renderedAsk;
        _renderedTurn = Turn;
        _renderedAnswer = Answer;
        _renderedCurrency = Currency;
        _renderedAsk = Turn.Ask;
        _wasStreaming = Streaming;
    }

    /// <summary>Only a turn still streaming draws again; a finished one keeps what it drew.</summary>
    protected override bool ShouldRender() => _shouldRender;

    /// <summary>
    /// The images the turn's tools gave, its subagents' included (FX22): drawn as images wherever the turn's text or
    /// a delegation card's answer shows them.
    /// </summary>
    private IReadOnlySet<string> Shown => ImageSources.Of(Turn);

    private ElementReference _answer;

    /// <summary>Only runs after this turn actually re-rendered, so finished turns aren't rescanned.</summary>
    protected override async Task OnAfterRenderAsync(bool firstRender) =>
        await Code.InvokeVoidAsync("highlightBlocks", _answer);

    /// <summary>Lets the module go, if it was ever loaded.</summary>
    public ValueTask DisposeAsync() => _code?.DisposeAsync() ?? ValueTask.CompletedTask;
}
