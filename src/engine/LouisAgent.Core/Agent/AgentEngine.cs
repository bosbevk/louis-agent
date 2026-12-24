using LouisAgent.Core.Llm.ToolChoice;
using System.Runtime.CompilerServices;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Approvals.Answers;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using LouisAgent.Core.Agent.Commands;
using LouisAgent.Core.Agent.EngineTools;
using LouisAgent.Core.Agent.EngineTools.ToolSearch;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Turns;
using LouisAgent.Core.Agent.Turns.Pacing;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.SubSessions;
using LouisAgent.Core.Llm.Thinking;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Agent.Turns.Guards;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sessions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Agent;

/// <summary>
/// One agent: its tools, its skills and the model behind <see cref="IChatClient"/>, wired once. A turn runs on
/// <see cref="TurnRunner"/> over the <see cref="ChatPipeline"/>, where <see cref="FunctionInvokingChatClient"/> runs
/// the tool-call loop until the model produces a final answer; its own skills and what the user types as a command are
/// <see cref="EngineSkills"/>'. Provider specifics live entirely behind <see cref="IChatClient"/>.
/// </summary>
/// <remarks>
/// Facade (Gang of Four): a host talks to this one class, and the constructor only puts in order what the parts it
/// holds set up, so a change to how a turn runs or how skills are reached stays in that part's class.
/// </remarks>
public sealed class AgentEngine
{
    /// <summary>The engine's own lines: a model without tools.</summary>
    private static readonly ILogger Log = AgentLogging.For<AgentEngine>();

    /// <summary>The engine's own skills: the library, the door, drafting, reload and the user commands.</summary>
    private readonly EngineSkills _skills;

    /// <summary>The tools the model is offered.</summary>
    private readonly ToolRegistry _registry;

    /// <summary>What stops a cut-off call and summarises an oversized result.</summary>
    private readonly ToolCallGuards _guards;

    /// <summary>One turn on the pipeline.</summary>
    private readonly TurnRunner _turns;

    /// <summary>Whether a turn's text is paced on its way out (<c>Agent:StreamPace</c>).</summary>
    private readonly bool _paced;

    /// <summary>The clock that paces a turn's text.</summary>
    private readonly TimeProvider _clock;

    /// <summary>What a chat resumed on moved tools does with its saved thinking: the provider's way.</summary>
    private readonly IStaleThinking _staleThinking;

    /// <summary>What tells a turn that someone else talked to an agent its chat asked.</summary>
    private readonly AskedWorkNotice _askedWork;

    /// <summary>
    /// The system prompt: the principles, the role, the identity's skills and the guides, read once when the engine
    /// is built, since all of it is built in.
    /// </summary>
    public string SkillDocumentation { get; }

    /// <summary>
    /// Which agent this is, as a trace names it: the factory gives a role's engine its role and a session's
    /// engine the default mode; one built by hand is named for its host.
    /// </summary>
    public string Name { get; }

    /// <summary>The folder the agent's file and git tools work in.</summary>
    public string WorkspaceRoot { get; }

    /// <summary>
    /// The account every process the agent starts runs as, and the host's own process on the workspace with it.
    /// </summary>
    public ChildAccount ChildAccount { get; }

    /// <summary>Whether the model takes tools; without, it gets none and is told so.</summary>
    public bool SupportsTools { get; }

    /// <summary>
    /// Whether model requests are recorded (a usage sink was given). Hosts show usage only then; otherwise /usage says
    /// usage isn't tracked rather than "nothing yet".
    /// </summary>
    public bool RecordsUsage { get; }

    /// <summary>
    /// The currency usage lines and /usage show costs in; null shows them as charged. Hosts give it to their
    /// <see cref="UsageSession"/>s.
    /// </summary>
    public DisplayCurrency? Display { get; }

    /// <summary>The tools the model is offered now, agent-built ones included.</summary>
    public IReadOnlyList<AITool> Tools => _registry.Live;

    /// <summary>The tool-call guards in this engine's pipeline (tests call them directly).</summary>
    internal ToolCallGuards Guards => _guards;

    /// <summary>
    /// Raised when a tool's description changes, so hosts that publish <see cref="Tools"/> can resync: an approval or
    /// a reload changes the approved skills <c>UseSkill</c> lists.
    /// </summary>
    public event Action? ToolsChanged
    {
        add => _skills.Library.Changed += value;
        remove => _skills.Library.Changed -= value;
    }

    /// <summary>
    /// The skills folder: the approved skills <c>UseSkill</c> reaches, and the drafts <c>CreateSkill</c> writes into
    /// its <c>drafts/</c>; null leaves the agent no skills of its own.
    /// </summary>
    public string? SkillsDirectory { get; }

    /// <summary>
    /// The skills this engine reaches, kept by their owner, which the host's engines share: what the skills' routes
    /// serve on the host that owns them.
    /// </summary>
    public ISkillLibrary Skills => _skills.Library;

    /// <summary>
    /// Reasoning effort for each turn (the model's thinking is streamed to hosts); null disables thinking.
    /// </summary>
    public ReasoningEffort? Thinking { get; }

    /// <summary>The limits this engine keeps to, as the host set them.</summary>
    internal EngineLimits Limits { get; }

    /// <summary>
    /// Builds the agent's parts once and registers its tools; a model without tools gets none. Only the builder calls
    /// it, with the parts it was given.
    /// </summary>
    /// <param name="skillProvider">Where the system prompt's skills are read from.</param>
    /// <param name="chatClient">The model.</param>
    /// <param name="options">The agent's settings.</param>
    /// <param name="parts">Every other part, each at its default where it wasn't named.</param>
    internal AgentEngine(ISkillProvider skillProvider, IChatClient chatClient, AgentOptions options,
        AgentEngineParts parts)
    {
        Name = parts.Name;
        Limits = parts.Limits;
        Thinking = parts.Thinking;
        Display = parts.Display;
        SkillsDirectory = parts.SkillsDirectory;
        SupportsTools = parts.SupportsTools;
        RecordsUsage = parts.UsageSink is not null;
        WorkspaceRoot = Path.GetFullPath(options.WorkspaceRoot);
        ChildAccount = options.Scripts.Account;
        SkillDocumentation = Normalise(skillProvider.Documentation);

        var search = new ToolSearchSetup(parts.ToolSearch, options.ToolSearch, parts.Kept);
        // Below the replay, so what the provider marks never reaches the history or the recordings' keys.
        chatClient = search.Around(chatClient);
        var owedChoice = parts.OwedToolChoice ?? ForcedToolChoice.Instance;
        _staleThinking = parts.StaleThinking ?? StripStaleThinking.Instance;
        _askedWork = new AskedWorkNotice(options, Limits.Delegation, parts.PeerHttp, parts.Replay);
        // An audit record says when a call really happened, a played-back one too, so it reads the real clock, never
        // the agent's, which a replay sets to the recording's. Its key is read from the engine's own settings, once, so
        // every tool it audits hashes under the same one. Its readable cap is held here too, since limits made in code
        // never pass the settings' check.
        Limits.Host.CheckAuditReadableCharacters();
        _registry = new ToolRegistry(parts.Audit, AuditHashKey.Of(options), Limits.Host, SupportsTools, parts.Replay,
            TimeProvider.System);
        var library = parts.SharedSkills ??
                      SkillLibrary.ReadWhenNeeded(SkillsDirectory,
                          SkillRunner.For(WorkspaceRoot, options.Scripts, Limits.Host));
        var tools = new ToolList(_registry.Live, parts.Approvals, parts.ToolsetNotes);
        _skills = new EngineSkills(WorkspaceRoot, library, Display, Limits.Host, options.Scripts, tools);

        _guards = new ToolCallGuards(_registry,
            ChatPipeline.BuildSummaryClient(chatClient, parts.UsageSink, parts.UsageMapper, parts.Replay),
            Limits);
        _paced = options.StreamPace;
        _clock = parts.Clock ?? TimeProvider.System;
        _turns = new TurnRunner(
            ChatPipeline.Build(chatClient, _guards, parts.UsageSink, parts.UsageMapper, parts.ConcurrentToolCalls,
                Limits.Turns.ToolRounds, parts.Replay), _registry,
            SkillDocumentation, Thinking, SupportsTools, Name, _staleThinking, parts.Approvals, Limits.Turns,
            owedChoice);

        if (!SupportsTools)
        {
            Log.Log(LogLevel.Warning, AgentLogMessage.ModelWithoutTools);
            return;
        }

        OwnTools.Register(_registry, _skills.Tools(), options, parts.Toolsets, parts.SelfExtension, parts.Clock);
        // Once the tools are in: which of them wait to be found, and the search that finds them.
        search.Decide(_registry);
    }

    /// <summary>
    /// Starts a builder, the one way to make an engine: its skills, its model, its settings and the host's limits are
    /// given here, and each other part is a fluent call on <see cref="AgentEngineBuilder"/>.
    /// </summary>
    public static AgentEngineBuilder CreateBuilder(ISkillProvider skillProvider, IChatClient chatClient,
        AgentOptions options, EngineLimits limits) =>
        new(skillProvider, chatClient, options, limits);

    /// <summary>
    /// Keeps the one tool named and drops every other, for a lookup agent's one task
    /// (<see cref="ToolRegistry.KeepOnly"/>).
    /// </summary>
    public void KeepOnlyTool(string name) => _registry.KeepOnly(name);

    /// <summary>
    /// Registers a tool discovered outside, e.g. in Rider's MCP; false when it's a duplicate or tools are off.
    /// </summary>
    public bool RegisterDiscoveredTool(string name, string description) =>
        _registry.RegisterDiscovered(name, description);

    /// <summary>
    /// A new chat, opening with the system prompt, and the no-tools notice when the model takes none.
    /// </summary>
    public Conversation StartConversation() => _turns.NewConversation();

    /// <summary>
    /// A saved chat brought back: it opens with the system prompt it was saved with, not today's, and sends today's
    /// tools, knowing whether they differ from those its saved turns were sent with. The host adds the turns after.
    /// </summary>
    /// <param name="systemPrompt">The system prompt the chat was saved with.</param>
    /// <param name="savedTools">
    /// The marks of the tools its saved turns were sent with, every one, since a chat that lived through a release
    /// holds turns of each; none when it had no turn.
    /// </param>
    /// <param name="savedMessages">Its saved turns' messages, in order.</param>
    public Conversation ResumeConversation(string systemPrompt, IReadOnlyCollection<ToolsFingerprint>? savedTools,
        IReadOnlyList<ChatMessage> savedMessages)
    {
        var conversation = _turns.ResumedConversation(systemPrompt, savedTools);
        // Thinking saved under other tools may no longer match them; the provider's strategy says what to send.
        var said = conversation.ToolsChangedSinceSaved ? _staleThinking.Restore(savedMessages) : savedMessages;
        conversation.AddRange(said);
        return conversation;
    }

    /// <summary>
    /// One prompt, the reply whole (<see cref="TurnRunner.ProcessAsync"/>): the turn, tool calls included, lands in
    /// <paramref name="conversation"/>, while a reply that fails or is stopped keeps nothing there, the calls that ran
    /// included. It's for a host with no approval policy, such as another agent built on core: it doesn't answer a call
    /// approved for this chat itself, and a turn that ends waiting on a person returns without saying so, so a host
    /// whose policy asks streams instead.
    /// </summary>
    public async Task<string> ProcessPromptAsync(Conversation conversation, string userInput,
        CancellationToken cancellationToken = default)
    {
        await NoteAskedWorkAsync(conversation, cancellationToken);
        return await _turns.ProcessAsync(conversation, userInput, cancellationToken);
    }

    /// <summary>
    /// One prompt, the reply streamed (<see cref="TurnRunner.StreamAsync"/>): text, each tool call and its outcome as
    /// they happen; the text at a steady pace in whole words when the host set Agent:StreamPace, the turn
    /// itself and its conversation untouched by it. A whole set of answers still waiting goes on first, kept first
    /// through <paramref name="keepFirst"/> as the answers' own turn keeps it, then the person's words.
    /// </summary>
    public IAsyncEnumerable<ChatResponseUpdate> StreamPromptAsync(Conversation conversation, string userInput,
        CancellationToken cancellationToken = default, Func<ChatMessage, CancellationToken, Task>? keepFirst = null)
    {
        var turn = RememberedCalls.AnsweredAsync(conversation,
            () => SaidAfterAnswersAsync(conversation, userInput, keepFirst, cancellationToken),
            () => _turns.StreamAnswersAsync(conversation, conversation.Answers.Take(conversation.Messages),
                cancellationToken), Limits.Turns.ToolRounds, cancellationToken);
        return _paced ? turn.Paced(_clock, cancellationToken) : turn;
    }

    /// <summary>
    /// A person's answer to one request for approval, by the request's id: kept for the turn that goes on, never run
    /// here, with how many requests still wait, and with whom the host names around it and when, for the record. An
    /// answer to a request that doesn't wait is refused.
    /// </summary>
    public ApprovalAnswerReceipt AnswerApproval(Conversation conversation, string requestId, ApprovalChoice choice) =>
        conversation.Answers.Record(conversation.Messages, requestId, choice, _registry.Clock);

    /// <summary>
    /// Every request for approval the chat asked, with where it stands and what it came to: the engine's truth, which
    /// a host's client shows rather than keeps its own. The host reads it while no turn runs.
    /// </summary>
    public ApprovalStatesReply ApprovalStates(Conversation conversation) =>
        conversation.Answers.StatesOf(conversation.Messages);

    /// <summary>
    /// The person's decision about a skill the agent made: every chat, only the chat that made it, or none; the typed
    /// /approve and /reject decide through the same operation. An approval or a keep holds only for the version whose
    /// hash it carries.
    /// </summary>
    public Task<SkillDecisionReceipt> DecideSkillAsync(Conversation conversation, string name,
        SkillDecision decision, string? hash, CancellationToken cancellationToken = default) =>
        _skills.Decisions.DecideAsync(conversation, name, decision, hash, cancellationToken);

    /// <summary>The hash of the draft waiting by this name, the version a decision about it holds for.</summary>
    public async Task<string?> DraftHashAsync(string name, CancellationToken cancellationToken = default) =>
        (await _skills.Library.HashOfAsync(name, cancellationToken))?.Value;

    /// <summary>
    /// What a waiting draft does, as its maker wrote it, with the hash of that version, for the card that asks about
    /// it; none when no draft has the name.
    /// </summary>
    public Task<WaitingDraft?> DraftWaitingAsync(string name, CancellationToken cancellationToken = default) =>
        _skills.Library.ReadDraftAsync(name, (draft, hash) => new WaitingDraft(draft.Description, hash.Value),
            cancellationToken);

    /// <summary>
    /// The turn the kept answers send, once every request has its answer, streamed as a prompt's is: the approved
    /// calls run, each as it was asked about, and the model reads what the rejected ones came to. A host that keeps
    /// its chats hands <paramref name="keepFirst"/>, which is given the answers before any call they approve runs; when
    /// it fails, nothing runs and the set waits to be answered again.
    /// </summary>
    public IAsyncEnumerable<ChatResponseUpdate> StreamAnswersAsync(Conversation conversation,
        CancellationToken cancellationToken = default, Func<ChatMessage, CancellationToken, Task>? keepFirst = null)
    {
        var turn = RememberedCalls.AnsweredAsync(conversation,
            () => KeptFirstAsync(conversation, keepFirst, cancellationToken),
            () => _turns.StreamAnswersAsync(conversation, conversation.Answers.Take(conversation.Messages),
                cancellationToken), Limits.Turns.ToolRounds, cancellationToken);
        return _paced ? turn.Paced(_clock, cancellationToken) : turn;
    }

    /// <summary>
    /// The person's answers taken as the turn starts, handed to the host to keep, and only then sent, so no call they
    /// approve runs before they are kept. A call cut off before is closed first, so what the host keeps is the
    /// history in its order, up to and including the answers.
    /// </summary>
    private async IAsyncEnumerable<ChatResponseUpdate> KeptFirstAsync(Conversation conversation,
        Func<ChatMessage, CancellationToken, Task>? keepFirst,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        conversation.CloseInterruptedCalls();
        var answers = conversation.Answers.Take(conversation.Messages);
        await conversation.Answers.Given.HandOverAsync(answers, keepFirst, cancellationToken);
        await foreach (var update in _turns.StreamAnswersAsync(conversation, answers, cancellationToken))
            yield return update;
    }

    /// <summary>
    /// The person's words, after a whole set of answers they left waiting goes on, kept first, as its own turn; over a
    /// set not yet whole, the words write it over, and the stream names its requests first.
    /// </summary>
    private async IAsyncEnumerable<ChatResponseUpdate> SaidAfterAnswersAsync(Conversation conversation,
        string userInput, Func<ChatMessage, CancellationToken, Task>? keepFirst,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (conversation.ApprovalsAnswered)
            await foreach (var update in KeptFirstAsync(conversation, keepFirst, cancellationToken))
                yield return update;
        else if (WrittenOverBy(conversation) is { } writtenOver)
            yield return writtenOver;
        await NoteAskedWorkAsync(conversation, cancellationToken);
        await foreach (var update in _turns.StreamAsync(conversation, userInput, cancellationToken))
            yield return update;
    }

    /// <summary>
    /// Keeps a note for the person's turn about each agent this chat asked that someone else talked to since, so the
    /// model is told before it reads their words.
    /// </summary>
    private async Task NoteAskedWorkAsync(Conversation conversation, CancellationToken cancellationToken)
    {
        var notes = await _askedWork.NotesAsync(conversation.PersonTurns, cancellationToken);
        foreach (string note in notes) conversation.Note(note);
    }

    /// <summary>
    /// Writes over the set a message finds waiting, then gives the update that names its requests: told only once it
    /// has happened, so a client that reads it and goes leaves the chat as the update says. None when nothing waits.
    /// </summary>
    private static ChatResponseUpdate? WrittenOverBy(Conversation conversation)
    {
        var writtenOver = conversation.WriteOverWaiting();
        if (writtenOver.Count == 0) return null;
        List<AIContent> named = [new ApprovalsWrittenOverContent(writtenOver)];
        return new ChatResponseUpdate(ChatRole.Assistant, named);
    }

    /// <summary>
    /// Reads the skills folder again (the <c>ReloadSkills</c> tool), so a skill dropped in by hand is reachable now and
    /// listed in the next chat.
    /// </summary>
    public Task<string> ReloadSkillsAsync(CancellationToken cancellationToken = default) =>
        _skills.Reload.ReloadSkills(cancellationToken);

    /// <summary>
    /// Answers a command the user typed, one of <see cref="UserCommand"/>'s or one typed wrong, without the model ever
    /// seeing it. A null reply says the input is no command, but a message for the model.
    /// </summary>
    /// <param name="input">What the user typed.</param>
    /// <param name="sessionUsage">
    /// The session's usage records so far, for /usage; null when the host doesn't track usage.
    /// </param>
    /// <param name="chat">
    /// The chat the command was typed in, whose tools /tools lists and whose model is told what /approve or /reject
    /// did; null lists the engine's tools and tells no model.
    /// </param>
    /// <param name="hostHelp">The host's own lines for the end of /help; null when it has nothing to add.</param>
    /// <param name="cancellationToken">Ends the wait for the skills' owner.</param>
    public Task<string?> HandleUserCommandAsync(string input, IReadOnlyList<UsageRecord>? sessionUsage = null,
        Conversation? chat = null, string? hostHelp = null, CancellationToken cancellationToken = default) =>
        _skills.Commands.HandleAsync(input, sessionUsage, chat, hostHelp, cancellationToken);

    /// <summary>
    /// What the model is sent must be the same bytes on every machine. Text read from the skill files, and a
    /// [Description] written as a multi-line raw string, take the line endings of the checkout (CRLF on Windows with
    /// autocrlf, LF on Linux); everything the engine sends uses LF.
    /// </summary>
    internal static string Normalise(string text) => text.ReplaceLineEndings("\n");
}
