using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Choices;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Wire;
using LouisAgent.Core.Prompting.Headers.Agent.Reading;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Library;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Replies.Skills.Library;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Prompting.Headers.Agent.Library.Remote;

/// <summary>
/// The skills of a host that doesn't own them: every draft, decision and use is the owner's, asked over its routes,
/// and what runs here is a snapshot the owner cut, written to a folder of its own and deleted after. An owner that
/// can't be reached refuses, so nothing is decided or run on a guess.
/// </summary>
/// <remarks>
/// Proxy: it stands where the owner's library stands, behind the same <see cref="ISkillLibrary"/>, so the door, the
/// tools and the commands don't know which they hold.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/proxy">Refactoring.Guru: Proxy</seealso>
public sealed class RemoteSkillLibrary : ISkillLibrary
{
    private static readonly ILogger Log = AgentLogging.For<RemoteSkillLibrary>();

    /// <summary>
    /// How often the owner is asked whether the approved skills changed; an unchanged list costs no body.
    /// </summary>
    private static readonly TimeSpan PollEvery = TimeSpan.FromSeconds(30);

    /// <summary>The owner's routes.</summary>
    private readonly SkillOwnerClient _owner;

    /// <summary>Where this host keeps the copies it reads: the approved list's, and each use's.</summary>
    private readonly string _copies;

    /// <summary>The folder the approved list was last written to, deleted when a newer one replaces it.</summary>
    private string? _approvedCopy;

    /// <summary>The approved skills as last read from the owner.</summary>
    private IReadOnlyList<Skill> _approved = [];

    /// <summary>One refresh at a time, so the owner's tag and the list it names always change together.</summary>
    private readonly SemaphoreSlim _refreshing = new(1, 1);

    /// <summary>One once the approved skills were first asked for of the owner.</summary>
    private int _read;

    /// <summary>The poll that asks the owner whether the approved skills changed, kept so it isn't collected.</summary>
    private ITimer? _poll;

    /// <summary>A library asking the owner through this client, its copies kept under this folder.</summary>
    internal RemoteSkillLibrary(HttpClient owner, string copies)
    {
        _owner = new SkillOwnerClient(owner);
        _copies = copies;
    }

    /// <summary>
    /// A library asking the owner at this address, with the agent's key, its copies under this folder; it asks again
    /// on the clock whether the approved skills changed.
    /// </summary>
    public static RemoteSkillLibrary Open(Uri owner, string? apiKey, string copies, TimeProvider clock)
    {
        var http = new HttpClient { BaseAddress = owner };
        if (apiKey is not null) http.DefaultRequestHeaders.Add("x-api-key", apiKey);
        var library = new RemoteSkillLibrary(http, copies);
        library._poll = clock.CreateTimer(_ => _ = library.RefreshQuietlyAsync(), null, PollEvery, PollEvery);
        return library;
    }

    /// <summary>The approved skills, read from the owner the first time they are asked for.</summary>
    public IReadOnlyList<Skill> Approved
    {
        get
        {
            // A sync read once, at the first listing, so the first chat lists what the owner has.
            if (Volatile.Read(ref _read) == 0) RefreshQuietlyAsync().GetAwaiter().GetResult();
            return _approved;
        }
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <summary>Reads the owner's approved skills when they changed, and says so; nothing when they didn't.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        Volatile.Write(ref _read, 1);
        // Held across the owner's answer: a slower, older answer landing after a newer one would leave its list
        // behind the newer tag, which the owner then answers as unchanged.
        await _refreshing.WaitAsync(cancellationToken);
        try
        {
            if (await _owner.ApprovedIfChangedAsync(cancellationToken) is not { } list) return;

            string folder = Path.Combine(_copies, "approved", Guid.NewGuid().ToString("N"));
            _approved = [.. list.Skills.Select(files => Copy(files, folder, SkillState.Approved)).OfType<Skill>()];
            string? old = Interlocked.Exchange(ref _approvedCopy, folder);
            if (old is not null && Directory.Exists(old)) Directory.Delete(old, recursive: true);
        }
        finally
        {
            _refreshing.Release();
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// Reads the approved skills again; an owner that can't be reached is logged, and the last list stays.
    /// </summary>
    private async Task RefreshQuietlyAsync()
    {
        try
        {
            await RefreshAsync(CancellationToken.None);
        }
        catch (SkillRefusedException refused)
        {
            var unreachable = new SkillsUnreachableHoles(refused.Message);
            Log.Log(LogLevel.Warning, SkillLogMessage.SkillsNotRefreshed, unreachable);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Skill>> DraftsAsync(CancellationToken cancellationToken)
    {
        var list = await _owner.DraftsAsync(cancellationToken);
        string folder = Path.Combine(_copies, "drafts", Guid.NewGuid().ToString("N"));
        return [.. list.Skills.Select(files => Copy(files, folder, SkillState.Drafted)).OfType<Skill>()];
    }

    /// <inheritdoc />
    public async Task<SkillDraftHash?> HashOfAsync(string name, CancellationToken cancellationToken) =>
        await _owner.DraftAsync(name, cancellationToken) is { Hash: { } hash } ? new SkillDraftHash(hash) : null;

    /// <inheritdoc />
    public async Task<T?> ReadDraftAsync<T>(string name, Func<Skill, SkillDraftHash, T> read,
        CancellationToken cancellationToken) where T : class
    {
        if (await _owner.DraftAsync(name, cancellationToken) is not { Hash: { } hash } files) return null;

        var version = new SkillDraftHash(hash);
        return WithCopy(files, SkillState.Drafted, skill => skill is null ? null : read(skill, version));
    }

    /// <inheritdoc />
    public async Task<SkillAnswer> DraftAsync(SkillDraft draft, CancellationToken cancellationToken)
    {
        try
        {
            var drafted = await _owner.PostDraftAsync(draft.Request(), cancellationToken);
            // The script ran in the owner's process, so what it heard there is said again here.
            if (drafted.OutcomeUnknown) EffectOutcome.ReportUnknown();
            return new SkillAnswer(drafted.Succeeded, drafted.Text);
        }
        catch (SkillRefusedException refused)
        {
            if (refused.OutcomeUnknown) EffectOutcome.ReportUnknown();
            return new SkillAnswer(false, refused.Message);
        }
    }

    /// <inheritdoc />
    public async Task<SkillDecisionStatus> ApproveAsync(string name, string? hash, CancellationToken cancellationToken)
    {
        var decided = await DecideAsync(name, SkillDecision.Approved, hash, cancellationToken);
        if (decided.Status == SkillDecisionStatus.Decided) await RefreshAsync(cancellationToken);
        return decided.Status;
    }

    /// <inheritdoc />
    public async Task<SkillDecisionStatus> KeepAsync(string name, string? hash, Action<SkillDraftHash> keep,
        CancellationToken cancellationToken)
    {
        var decided = await DecideAsync(name, SkillDecision.ThisChatOnly, hash, cancellationToken);
        if (decided is { Status: SkillDecisionStatus.Decided, Hash: { } kept }) keep(new SkillDraftHash(kept));
        return decided.Status;
    }

    /// <inheritdoc />
    public async Task<SkillDecisionStatus> RejectAsync(string name, CancellationToken cancellationToken) =>
        (await DecideAsync(name, SkillDecision.Rejected, hash: null, cancellationToken)).Status;

    /// <inheritdoc />
    public async Task<T> UseAsync<T>(string name, IReadOnlyDictionary<string, SkillDraftHash> ownDrafts,
        Func<Skill?, T> use, CancellationToken cancellationToken)
    {
        string? kept = ownDrafts.TryGetValue(name, out var hash) ? hash.Value : null;
        if (await _owner.SnapshotAsync(name, kept, cancellationToken) is not { } files) return use(null);

        return WithCopy(files, files.Hash is null ? SkillState.Approved : SkillState.Drafted, use);
    }

    /// <inheritdoc />
    public async Task ReloadAsync(CancellationToken cancellationToken)
    {
        await _owner.ReloadAsync(cancellationToken);
        await RefreshAsync(cancellationToken);
    }

    /// <summary>The owner's decision, its wire name the one the routes read.</summary>
    private Task<SkillDecidedReply> DecideAsync(string name, SkillDecision decision, string? hash,
        CancellationToken cancellationToken)
    {
        var request = new SkillDecisionRequest(decision.Wire()) { Hash = hash };
        return _owner.DecideAsync(name, request, cancellationToken);
    }

    /// <summary>Uses a copy of these files written for this one use, deleted once the use is done.</summary>
    private T WithCopy<T>(SkillFilesReply files, SkillState state, Func<Skill?, T> use)
    {
        string folder = Path.Combine(_copies, "runs", Guid.NewGuid().ToString("N"));
        try
        {
            return use(Copy(files, folder, state));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>These files written under the folder, read as a skill; none when they don't read as one.</summary>
    private static Skill? Copy(SkillFilesReply files, string folder, SkillState state)
    {
        string skill = Path.Combine(folder, files.Name);
        SkillFolderFiles.Write(files, skill);
        try
        {
            return SkillReader.Read(skill, state);
        }
        catch (SkillRefusedException)
        {
            return null;
        }
    }
}
