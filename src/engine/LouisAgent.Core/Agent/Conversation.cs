using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Approvals.Answers;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Door;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent;

/// <summary>
/// One chat with the agent: everything said in it so far, starting with the system prompt, and the tools it was
/// started with. A host keeps one per chat and hands it to every turn; it can read the messages and add to them,
/// never change one already there, the system prompt included: skills reloaded mid-chat reach the next chat.
/// </summary>
/// <remarks>
/// Encapsulate Collection (Fowler). The history used to be a bare list every host held and anyone could edit, and the
/// model checks its earlier thinking against everything sent before it, the tools included, so an edit can break a
/// chat. Owning the list here makes adding the only way in, and gives what belongs to a chat, its tools too, one place
/// to live.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0008-history-is-append-only.md">ADR 0008: history is append-only</seealso>
public sealed class Conversation
{
    /// <summary>What has been said, in order.</summary>
    private readonly List<ChatMessage> _messages;

    /// <summary>
    /// Starts a chat with its opening messages: the system prompt, and the no-tools notice if there is one.
    /// </summary>
    internal Conversation(IEnumerable<ChatMessage> opening) => _messages = [.. opening];

    /// <summary>The name of this chat.</summary>
    public ChatKey Key { get; } = new();

    /// <summary>Everything said so far, the system prompt first.</summary>
    public IReadOnlyList<ChatMessage> Messages => _messages;

    /// <summary>
    /// How many messages so far are the person's side of the chat, theirs and the engine's own, which numbers the next
    /// turn the same on a live run and its replay.
    /// </summary>
    internal int PersonTurns => _messages.Count(message => message.Role == ChatRole.User);

    /// <summary>The tools every request of this chat sends: the engine's, as they were at its first turn.</summary>
    internal IReadOnlyList<AITool>? Tools { get; private set; }

    /// <summary>
    /// The chat's tools, copied from the engine's live list at its first turn and kept from then on, each as it was
    /// sent, so a tool made, approved or rejected mid-chat reaches the next chat instead, and a rejected one never
    /// runs.
    /// </summary>
    /// <param name="live">The engine's tools now.</param>
    /// <param name="stillOffered">Whether the engine still offers a tool, by name.</param>
    internal IReadOnlyList<AITool> FreezeTools(IEnumerable<AITool> live, Func<string, bool> stillOffered) =>
        Tools ??= [.. live.Select(tool => Frozen(tool, stillOffered))];

    /// <summary>
    /// A function kept as it was sent; any other kind of tool has nothing that changes, and stays itself.
    /// </summary>
    private static AITool Frozen(AITool tool, Func<string, bool> stillOffered) =>
        tool is AIFunction function ? new FrozenTool(function, stillOffered) : tool;

    /// <summary>The skills this chat drafted that the person kept for it, each with its kept version.</summary>
    private readonly Dictionary<string, SkillDraftHash> _drafts = new(StringComparer.Ordinal);

    /// <summary>
    /// The drafts the person kept for this chat, which only it may use, each with the hash of the version kept; the
    /// library finds a draft for a chat only by these, so another chat's draft, one still waiting, or one changed
    /// since it was kept, is never reached.
    /// </summary>
    public IReadOnlyDictionary<string, SkillDraftHash> Drafts => _drafts;

    /// <summary>The skills this chat drafted that wait for the person's decision.</summary>
    private readonly HashSet<string> _awaiting = new(StringComparer.Ordinal);

    /// <summary>
    /// Notes a skill this chat drafted: it waits for the person's decision, and can't be used until it comes; drafted
    /// again, it is new words, so it waits again.
    /// </summary>
    internal void AwaitDecision(string name)
    {
        _drafts.Remove(name);
        _awaiting.Add(name);
    }

    /// <summary>
    /// The skills this chat drafted that wait for the person's decision, which none may use until it comes.
    /// </summary>
    public IReadOnlySet<string> DraftsAwaitingDecision => _awaiting;

    /// <summary>The person kept this version of the draft for this chat only: usable here, and nowhere else.</summary>
    internal void KeepForThisChat(string name, SkillDraftHash kept)
    {
        _awaiting.Remove(name);
        _drafts[name] = kept;
    }

    /// <summary>The person approved the draft for every chat, or dropped it: it is no longer this chat's own.</summary>
    internal void ForgetDraft(string name)
    {
        _awaiting.Remove(name);
        _drafts.Remove(name);
    }

    /// <summary>What changed outside the model's view since its last turn, to tell it on the next.</summary>
    private readonly List<string> _notes = [];

    /// <summary>
    /// Keeps a note for the model's next turn: what the person did outside the chat, such as /approve, which the host
    /// answers itself.
    /// </summary>
    internal void Note(string note) => _notes.Add(note);

    /// <summary>
    /// The person's answers to this chat's requests for approval, kept outside what has been said until every request
    /// has one.
    /// </summary>
    internal ApprovalAnswers Answers { get; } = new();

    /// <summary>Every request for approval that waits has the person's answer, so the turn can go on.</summary>
    public bool ApprovalsAnswered => Answers.IsWhole(_messages);

    /// <summary>The requests for approval that wait with no answer from the person yet.</summary>
    public int ApprovalsOutstanding => Answers.CountOutstanding(_messages);

    /// <summary>
    /// What the person's new message sends: the rejection of any request for approval they wrote over instead of
    /// answering, then their words with the notes kept since the last turn.
    /// </summary>
    internal List<ChatMessage> MessagesFor(string userInput) =>
    [
        .. Answers.RejectWaiting(_messages),
        new(ChatRole.User, WithNotes(userInput))
    ];

    /// <summary>
    /// The person's words, after a system-reminder of the notes kept since the last turn, as Claude Code tells its
    /// model what changed outside its view; each note is told once. Appended as part of the new message, so nothing
    /// already sent changes (ADR 0008).
    /// </summary>
    private string WithNotes(string userInput)
    {
        if (_notes.Count == 0) return userInput;

        var notes = new SystemReminderHoles(string.Join('\n', _notes));
        _notes.Clear();
        return MessageText.Format(SkillToolMessage.SystemReminder, notes) + userInput;
    }

    /// <summary>The mark of the tools this chat sends; none before its first turn.</summary>
    public ToolsFingerprint? ToolsFingerprint => Tools is null ? null : ToolsFingerprint.Of(Tools);

    /// <summary>
    /// Whether this chat was brought back on tools other than those its saved turns were sent with: a release changed
    /// them since, so the thinking in those turns may no longer match.
    /// </summary>
    public bool ToolsChangedSinceSaved { get; private set; }

    /// <summary>
    /// Takes today's tools for a chat brought back from the store, and notes whether they differ from those any of its
    /// saved turns were sent with; a chat saved before any turn has nothing to differ from.
    /// </summary>
    internal void ResumeOn(IEnumerable<AITool> today, Func<string, bool> stillOffered,
        IReadOnlyCollection<ToolsFingerprint>? saved)
    {
        FreezeTools(today, stillOffered);
        ToolsChangedSinceSaved = saved is not null && saved.Any(mark => mark != ToolsFingerprint);
    }

    /// <summary>Adds one message at the end.</summary>
    public void Add(ChatMessage message) => _messages.Add(message);

    /// <summary>
    /// Adds messages at the end, in order, such as a turn's opening or a turn brought back from the store; an answer
    /// among them that approves its call for this chat is remembered from then on, and one the person gave in this
    /// process has taken effect and waits for the record.
    /// </summary>
    public void AddRange(IEnumerable<ChatMessage> messages)
    {
        var added = messages.ToList();
        _messages.AddRange(added);
        Answers.RememberFrom(added);
        Answers.Given.Joined(added);
    }

    /// <summary>
    /// Opens a turn with the messages it sends. An approved call whose result the chat never got, as a restart midway
    /// or a whole reply that failed leaves it, is closed first, with a result that says it may have run, so the tool
    /// loop never runs it again; an answer an earlier turn left off the record is late from here.
    /// </summary>
    internal void OpenTurn(IReadOnlyList<ChatMessage> opening)
    {
        CloseInterruptedCalls();
        AddRange(opening);
        Answers.Given.OnTurnOpened();
    }

    /// <summary>
    /// Closes each approved call whose result the chat never got, with a result that says it may have run; nothing
    /// when every approved call has its result.
    /// </summary>
    internal void CloseInterruptedCalls() => AddRange(ApprovalAnswers.CloseInterrupted(_messages));

    /// <summary>
    /// Writes over the set still waiting when the person writes instead of answering: every request of it rejected in
    /// the history now, a kept answer too, so whoever is told of it is told what has already happened. Gives the ids
    /// written over; none when nothing waits.
    /// </summary>
    internal IReadOnlyList<string> WriteOverWaiting()
    {
        var waiting = Answers.WaitingRequestIds(_messages);
        if (waiting.Count == 0) return [];

        // A call cut off earlier is closed first, so the history keeps the order a turn opening would give it.
        CloseInterruptedCalls();
        AddRange(Answers.RejectWaiting(_messages));
        return waiting;
    }

    /// <summary>Adds a streamed reply at the end, its updates joined into whole messages.</summary>
    internal void AddMessages(IEnumerable<ChatResponseUpdate> updates) => _messages.AddMessages(updates);
}
