using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Chats.Approvals.Skills;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Controls.Turns;

/// <summary>One turn as the chat shows it: the message, the answer and their actions.</summary>
public partial class TurnView : IAsyncDisposable
{
    private JsModule? _code;

    /// <summary>The turn's own module, beside it: the code blocks' highlighting.</summary>
    private JsModule Code => _code ??= new JsModule(JS, FrameworkScripts.TurnView);

    [Parameter, EditorRequired] public Turn Turn { get; set; } = default!;
    [Parameter] public bool Streaming { get; set; }

    /// <summary>
    /// The visitor closed the budget's warning: the turn draws once more without it, finished or not. It isn't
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
    /// What a tap on Go on does, when the chat may go on past its budget: the page's runner carries the answer
    /// on. A chat that wires none still shows where its ask stands.
    /// </summary>
    [Parameter]
    public EventCallback<Turn> GoOn { get; set; }

    /// <summary>The visitor tapped Go on: the page is told which turn stopped.</summary>
    private Task GoOnAsync() => GoOn.InvokeAsync(Turn);

    /// <summary>
    /// What a tap on Start a new chat does, under a message a full chat no longer took: the chat's owner leaves it.
    /// </summary>
    [Parameter]
    public EventCallback StartNew { get; set; }

    /// <summary>Told of the person's answer to a call the turn waits on.</summary>
    [Parameter]
    public EventCallback<ApprovalAnswer> Answered { get; set; }

    /// <summary>Told of the person's decision about a skill the agent made in the turn.</summary>
    [Parameter]
    public EventCallback<SkillAnswer> Decided { get; set; }

    /// <summary>Passes a decision on; the finished turn draws again, so the card shows it.</summary>
    private Task DecideAsync(SkillAnswer answer)
    {
        _shouldRender = true;
        return Decided.InvokeAsync(answer);
    }

    /// <summary>Passes an answer on; the finished turn draws again, so the card shows it.</summary>
    private Task AnswerAsync(ApprovalAnswer answer)
    {
        _shouldRender = true;
        return Answered.InvokeAsync(answer);
    }

    /// <summary>A site's actions under the user's message, such as copy and edit; none by default.</summary>
    [Parameter]
    public RenderFragment<Turn>? UserActions { get; set; }

    /// <summary>A site's actions under a finished answer, such as copy and regenerate; none by default.</summary>
    [Parameter]
    public RenderFragment<Turn>? AnswerActions { get; set; }

    /// <summary>The currency costs are shown in; a change re-draws finished turns too.</summary>
    [Parameter]
    public CurrencyChoice? Currency { get; set; }

    /// <summary>
    /// Whether the answer shows what it thought and the tools it called; off, its words alone.
    /// </summary>
    [Parameter]
    public bool ShowWork { get; set; } = true;

    /// <summary>
    /// Whether a finished answer shows what it used and cost; off on a business's website, where a customer never
    /// sees tokens.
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
    /// Whether the visitor's message is a bubble; not when a card before it already shows it.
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

    /// <summary>How many of the turn's requests for approval had their answer when it last drew.</summary>
    private int _renderedAnswers;

    /// <summary>
    /// How many of the turn's requests for approval have their answer now, and of its skills their decision.
    /// </summary>
    private int Answers => Turn.Approvals.Count(request => request.State != ApprovalState.Waiting) +
                           Turn.DraftedSkills.Count(skill => skill.Decision is not null);

    /// <summary>
    /// Finished turns don't change, so only the streaming one (and its final render) is redrawn; markdown isn't
    /// re-parsed for the whole conversation on every streamed word. A finished turn draws once more when the visitor
    /// answers it, so the cards it offered fold, when its ask to go on past a budget has a new answer, and when one of
    /// its requests for approval has its answer.
    /// </summary>
    protected override void OnParametersSet()
    {
        _shouldRender = Streaming || _wasStreaming || !ReferenceEquals(Turn, _renderedTurn) ||
                        Currency != _renderedCurrency || Answer != _renderedAnswer || Turn.Ask != _renderedAsk ||
                        Answers != _renderedAnswers;
        _renderedTurn = Turn;
        _renderedAnswer = Answer;
        _renderedCurrency = Currency;
        _renderedAsk = Turn.Ask;
        _renderedAnswers = Answers;
        _wasStreaming = Streaming;
    }

    /// <summary>Only a turn still streaming draws again; a finished one keeps what it drew.</summary>
    protected override bool ShouldRender() => _shouldRender;

    /// <summary>
    /// The images the turn's tools gave, its subagents' included: drawn as images wherever the turn's text or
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
