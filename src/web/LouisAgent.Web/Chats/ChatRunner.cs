using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Web.Api;
using LouisAgent.Web.Api.Approvals;
using LouisAgent.Web.Api.Budgets;
using LouisAgent.Web.Chats.Approvals;
using LouisAgent.Web.Chats.Approvals.Skills;
using LouisAgent.Web.Chats.Asks;
using LouisAgent.Web.Chats.Files;
using LouisAgent.Web.Chats.Playing;
using LouisAgent.Web.Chats.Words;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using Microsoft.AspNetCore.Components.Forms;

namespace LouisAgent.Web.Chats;

/// <summary>
/// A chat's life, the same for every chat page: the draft and its attachments, the session opened on the first
/// message, each turn started and handed to <see cref="TurnPlayer"/> to play, stop, and the errors in the app's words.
/// The page keeps the layout: it hands the runner how to open a session (which toolsets, which role, where the user
/// is), navigates when <see cref="SessionOpened"/> fires, and redraws on <see cref="Changed"/>.
/// </summary>
public sealed class ChatRunner(
    AgentApi api,
    ChatStore store,
    ChatText text,
    Func<Task<string>> openSession,
    TimeProvider? clock = null) : IAsyncDisposable
{
    /// <summary>The largest file a person may attach, read as text.</summary>
    public const long MaxAttachmentBytes = 1_000_000;

    /// <summary>
    /// The clock the turns' redraws and the asks' watch run on; the system's unless a test gives its own.
    /// </summary>
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <summary>The site's budgets as the API answers them.</summary>
    private readonly BudgetApi _budgets = new(api);

    /// <summary>How a failure and a chat's title are said in the app's words.</summary>
    private readonly ChatWords _words = new(text);

    /// <summary>The chat's asks to go on past its budget, made when first needed.</summary>
    private ChatAsks? _asks;

    /// <summary>What plays each turn's events, made when first needed.</summary>
    private TurnPlayer? _player;

    /// <summary>The chat's answers to its requests for approval, made when first needed.</summary>
    private ChatApprovals? _approvals;

    /// <summary>The chat's answers to its requests for approval, through the API's two routes.</summary>
    private ChatApprovals Approvals => _approvals ??= new ChatApprovals(new ApprovalApi(api), _words, _clock);

    /// <summary>The chat's asks to go on past its budget, each answer redrawing the page.</summary>
    private ChatAsks Asks => _asks ??= new ChatAsks(_budgets, _clock, () => Changed?.Invoke());

    /// <summary>What plays each turn's events, telling this runner's listeners as it goes.</summary>
    private TurnPlayer Player => _player ??= new TurnPlayer(store, text, _words, _clock, () => Changed?.Invoke(),
        call => ToolCalled?.Invoke(call), () => TurnEnded?.Invoke());

    /// <summary>
    /// The chat the page shows; the page sets it from its route, the runner sets it when a session opens.
    /// </summary>
    public Chat? Chat { get; set; }

    /// <summary>What the person is writing, sent with the next message.</summary>
    public string Draft { get; set; } = "";

    /// <summary>The files attached to the next message.</summary>
    public List<Attachment> Attachments { get; } = [];

    /// <summary>The page the visitor is reading, sent with the next message and then forgotten.</summary>
    public Page? Page { get; set; }

    /// <summary>
    /// The pages of the agents' windows on the visitor's screen, sent with every message, so an ask to one of those
    /// agents sends it its page.
    /// </summary>
    public IReadOnlyList<WindowPage>? Windows { get; set; }

    /// <summary>A turn is playing now.</summary>
    public bool Streaming => _player?.Playing == true;

    /// <summary>What went wrong outside a turn, in the app's words; none when nothing did.</summary>
    public string? Notice { get; set; }

    /// <summary>
    /// Raised when the page should redraw: the turn started, text arrived (throttled), the turn ended, files were
    /// attached, or a send or stop failed with a notice.
    /// </summary>
    public event Action? Changed;

    /// <summary>A new chat's session was opened: the page navigates to it.</summary>
    public event Action<string>? SessionOpened;

    /// <summary>A turn ended, however it ended: a site refreshes whatever the agent may have changed here.</summary>
    public event Action? TurnEnded;

    /// <summary>
    /// A tool call arrived in the turn, once per call, so a page can act on it while the turn still streams.
    /// </summary>
    public event Action<Block>? ToolCalled;

    /// <summary>
    /// A message can go: no turn plays, neither the chat nor the person's place here is gone, and there are words or a
    /// file.
    /// </summary>
    public bool CanSend => !Streaming && !api.IsChoiceGone && Chat?.Ended != true &&
                           (Draft.Trim().Length > 0 || Attachments.Count > 0);

    /// <summary>
    /// Takes up the newest talk this browser saved, when the runner holds none: after a reload the visitor carries
    /// on where they were, and a talk that stopped at a budget that asks checks its ask again. A talk the server has
    /// let go, or one they left for a new one, stays behind, so they start afresh.
    /// </summary>
    public async Task ResumeAsync()
    {
        if (Chat is not null) return;
        if (!store.Loaded) await store.LoadAsync();

        // Only the newest talk counts: when that one has ended or was left, an older one is not brought back.
        if (store.Chats.MaxBy(chat => chat.UpdatedAt) is not { Ended: false, LeftForANewOne: false } newest) return;
        // Something may have started a talk while the store was being read; that one stays.
        if (Chat is not null) return;

        Chat = newest;
        Changed?.Invoke();
        // A talk that stopped at a budget that asks checks its ask again, since its state isn't saved.
        if (newest.Turns is [.., { AsksToGoOn: true } last]) Asks.Watch(newest.SessionId, last);
    }

    /// <summary>Sends the draft with its attachments, and clears both.</summary>
    public async Task SendAsync()
    {
        if (!CanSend) return;

        string message = Draft.Trim();
        var attachments = Attachments.ToList();
        var page = Page;
        Page = null;
        Draft = "";
        Attachments.Clear();
        await StartTurnAsync(message, attachments, page);
    }

    /// <summary>
    /// One turn: a session is opened for a new chat (<paramref name="title"/> names it, else its first message does),
    /// the turn is added and streamed, and the chat saved when the stream ends, however it ends.
    /// </summary>
    /// <param name="carryOn">
    /// Whether the turn carries the answer on past an ask budget, with no words of the person's own.
    /// </param>
    public async Task StartTurnAsync(string message, List<Attachment> attachments, Page? page = null,
        string? title = null, bool carryOn = false)
    {
        Notice = null;
        Asks.Stop();
        if (Chat is null)
        {
            try
            {
                string sessionId = await openSession();
                Chat = store.Open(sessionId, title ?? _words.WriteTitle(message, attachments));
                SessionOpened?.Invoke(sessionId);
            }
            catch (Exception ex)
            {
                Page ??= page;
                Notice = _words.Describe(ex);
                GiveBack(message, attachments);
                return;
            }
        }

        var chat = Chat;
        var turn = Turn.Of(message, attachments);
        chat.Add(turn, _clock.GetUtcNow());

        // A turn the server paced is marked so, for its caption to leave the page's own pacer off.
        var events = api.StreamMessageAsync(chat.SessionId, message, attachments, page, Windows,
            onServerPaced: () => turn.ServerPaced = true, carryOn: carryOn);
        await Player.PlayAsync(chat, turn, events);

        if (turn.Refusal is not null) GiveBack(message, attachments);
        // A stop at a budget that asks to go on: the chat checks where its ask stands.
        if (turn.AsksToGoOn) Asks.Watch(chat.SessionId, turn);
    }

    /// <summary>
    /// Puts a message that was never taken back in the box, before what was written and attached since, and tells the
    /// page to draw it. One that was for a home or company the person can't use any more isn't given back.
    /// </summary>
    private void GiveBack(string message, List<Attachment> attachments)
    {
        if (api.IsChoiceGone) return;
        Draft = string.Join('\n', new[] { message, Draft }.Where(words => !string.IsNullOrWhiteSpace(words)));
        Attachments.InsertRange(0, attachments);
        Changed?.Invoke();
    }

    /// <summary>
    /// Leaves a full chat for a new one, whose session opens on its first message, and sends nothing. The refused
    /// words wait in the box, unless the visitor is writing something else there.
    /// </summary>
    public async Task StartNewChatAsync()
    {
        if (Chat is not { } left || Streaming) return;
        Asks.Stop();
        Notice = null;
        if (string.IsNullOrWhiteSpace(Draft)) Draft = left.Refused?.UserText ?? "";
        left.LeftForANewOne = true;
        Chat = null;
        await store.SaveAsync();
        Changed?.Invoke();
    }

    /// <summary>
    /// Carries the answer on past an ask budget, in two calls: the chat asks to go on, which
    /// the owner's own chat is granted and a visitor's is allowed once approved, then sends a message that asks the
    /// model to carry on, with no words of the person's own. Refused, the notice says it can't go on yet.
    /// </summary>
    public async Task CarryOnAsync(Turn stopped)
    {
        if (Chat is null || Streaming) return;
        if (await Asks.GoOnAsync(Chat.SessionId, stopped))
        {
            await StartTurnAsync("", [], carryOn: true);
            return;
        }

        Notice = text.CantGoOnYet;
        Changed?.Invoke();
    }

    /// <summary>
    /// The person's answer to one request: sent, and, once every request of the turn has its answer, the turn they
    /// send played as a message's turn is.
    /// </summary>
    public async Task AnswerApprovalAsync(ApprovalAnswer answer)
    {
        if (Chat is not { } chat || Streaming) return;
        // A request already answered, or written over by a later message, has nothing left to send.
        if (answer.Request.State != ApprovalState.Waiting) return;
        var sent = await Approvals.AnswerAsync(chat.SessionId, answer);
        Notice = sent.Refusal;
        // A refused answer may be a stale card: it shows what the API holds instead.
        if (sent.Refusal is not null) await ShowApprovalsAsTheApiHoldsThemAsync();
        Changed?.Invoke();
        if (!sent.GoesOn) return;

        var turn = new Turn();
        chat.Add(turn, _clock.GetUtcNow());
        await Player.PlayAsync(chat, turn, Approvals.GoOn(chat.SessionId, () => turn.ServerPaced = true));
        // A turn that couldn't go on leaves the set as the API holds it, perhaps waiting again.
        if (turn.Error is not null) await ShowApprovalsAsTheApiHoldsThemAsync();
    }

    /// <summary>
    /// Shows the open chat's cards as the API holds their requests, as a chat opens and after a turn that couldn't go
    /// on: the browser shows the engine's decisions, never its own. A busy API is asked again for a while; opening
    /// another chat, or none, stops that.
    /// </summary>
    public async Task ShowApprovalsAsTheApiHoldsThemAsync()
    {
        await Approvals.ShowAsTheApiHoldsAsync(Chat);
        Changed?.Invoke();
    }

    /// <summary>
    /// The person's decision about a skill the agent made: sent, shown on the skill, and no turn played; a refused one
    /// says why.
    /// </summary>

    public async Task DecideSkillAsync(SkillAnswer answer)
    {
        if (Chat is not { } chat || Streaming) return;
        Notice = (await Approvals.DecideAsync(chat.SessionId, answer)).Refusal;
        Changed?.Invoke();
    }

    /// <summary>Asks the API to cancel the turn; if it refuses, the notice says why.</summary>
    public async Task StopAsync()
    {
        if (Chat is null) return;
        try
        {
            await api.CancelAsync(Chat.SessionId);
        }
        catch (Exception ex)
        {
            // The stop button can sit in a child component; the page is told to redraw so the notice shows.
            Notice = _words.Describe(ex);
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Attaches the chosen text files, each capped at 1 MB; a larger one is refused with a notice, and the page is
    /// told to redraw so the notice shows.
    /// </summary>
    public async Task AddFilesAsync(InputFileChangeEventArgs e)
    {
        string? refusal = await new AttachmentReader(text, MaxAttachmentBytes).AddAsync(e, Attachments);
        Notice = refusal ?? Notice;
        Changed?.Invoke();
    }

    /// <summary>
    /// Marks an answer closed and saves the chat, so the answer stays closed after a reload, in another tab
    /// and in the whole chat alike.
    /// </summary>
    public async Task PutAwayAsync(Turn turn)
    {
        turn.PutAway = true;
        await store.SaveAsync();
    }

    /// <summary>The visitor's day, by this chat's session; none without a session or budgets.</summary>
    public Task<VisitorBudgetReply?> ReadVisitorDayAsync() =>
        Chat?.SessionId is { Length: > 0 } session
            ? _budgets.GetVisitorDayAsync(session)
            : Task.FromResult<VisitorBudgetReply?>(null);

    /// <summary>Deletes a chat here and on the server; true when it was the one shown, so the page leaves it.</summary>
    public async Task<bool> DeleteChatAsync(Chat chat)
    {
        try
        {
            await api.DeleteSessionAsync(chat.SessionId);
        }
        catch (Exception)
        {
            // The local copy is removed either way.
        }

        store.Chats.Remove(chat);
        await store.SaveAsync();
        bool shown = ReferenceEquals(chat, Chat);
        if (shown) Chat = null;
        return shown;
    }

    /// <summary>Keeps the API key and clears the notice that asked for it.</summary>
    public async Task SaveApiKeyAsync(string? apiKey)
    {
        await store.SaveApiKeyAsync(apiKey);
        Notice = null;
    }

    /// <summary>Stops what the runner still does in the background, asking about approvals, as the page goes.</summary>
    public ValueTask DisposeAsync() => _approvals?.DisposeAsync() ?? ValueTask.CompletedTask;
}
