using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Reading;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Seeding;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Library;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;

/// <summary>
/// The skills an engine has: every skill folder in the skills folder but <c>drafts/</c>, approved, in name
/// order, so what a chat is shown is the same on every run and its cached prompt holds. A folder with no
/// <c>SKILL.md</c> isn't a skill and is passed over; a skill that won't read is logged with its reason and left out, so
/// one broken skill never keeps the others from a chat. A decision about a draft holds only for the version the person
/// read, named by its hash.
/// </summary>
/// <remarks>
/// Optimistic Offline Lock: the person reads a draft with no lock held, and the decision carries the hash of what they
/// read; the library checks it against the draft on disk and acts in one step, under the lock a new draft's publish
/// takes too, so a draft replaced while the person read is never decided on the old one's hash.
/// </remarks>
/// <seealso href="https://agentskills.io/specification">Agent Skills: the specification</seealso>
/// <seealso href="https://martinfowler.com/eaaCatalog/optimisticOfflineLock.html">Fowler: Optimistic Offline Lock</seealso>
public sealed class SkillLibrary : ISkillLibrary
{
    private static readonly ILogger Log = AgentLogging.For<SkillLibrary>();

    private readonly string _skillsFolder;

    /// <summary>What runs a drafted skill's script, so a draft is proved here before it is published.</summary>
    private readonly SkillRunner _prover;

    /// <summary>
    /// Held while a draft is published, checked and decided on, or dropped, and while the folder is read, so a reader
    /// never meets a folder half moved and a move never meets a file a reader holds open.
    /// </summary>
    private readonly Lock _drafts = new();

    private SkillLibrary(string skillsFolder, SkillRunner prover)
    {
        _skillsFolder = skillsFolder;
        _prover = prover;
        StagingSweep.Sweep(skillsFolder, TimeProvider.System);
        Approved = SkillsIn(skillsFolder, SkillState.Approved);
    }

    /// <summary>The approved skills, by name; read again when one is approved.</summary>
    public IReadOnlyList<Skill> Approved { get; private set; }

    /// <summary>
    /// The approved skills changed, by an approval or a reload: the door's listing is different, which a host that
    /// publishes the engine's tools, as the MCP server does, republishes.
    /// </summary>
    public event Action? Changed;

    /// <summary>The skills folder this library reads.</summary>
    internal string Folder => _skillsFolder;

    /// <summary>
    /// Uses the skill a chat may use by this name, or none: an approved one, or a draft only when the chat kept that
    /// version of it, so another chat's draft, or one changed since, is never used.
    /// </summary>
    /// <remarks>
    /// Execute Around Method: the skill is checked and copied in one step, under the lock a publish and an approval
    /// take, and the use reads and runs the snapshot, which the library deletes after. So what runs is the version the
    /// use began with, an approved skill's too, even when another lands mid-run, and no caller can forget the copy.
    /// </remarks>
    /// <param name="name">The skill's name.</param>
    /// <param name="ownDrafts">The drafts the asking chat kept, each with the hash of the version it kept.</param>
    /// <param name="use">What to do with the skill, or with none.</param>
    public T Use<T>(string name, IReadOnlyDictionary<string, SkillDraftHash> ownDrafts, Func<Skill?, T> use)
    {
        // A name that isn't a skill's is no skill, so it never becomes a folder.
        if (!SkillName.IsValid(name)) return use(null);

        bool approved = Approved.Any(skill => skill.Name == name);
        if (!approved && !ownDrafts.ContainsKey(name)) return use(null);

        string attempt = Path.Combine(_skillsFolder, SkillFiles.Staging(Guid.NewGuid().ToString("N")));
        try
        {
            string copy = Path.Combine(attempt, name);
            var snapshot = approved ? SnapshotOfApproved(name, copy) : SnapshotOfKept(name, ownDrafts[name], copy);
            return use(snapshot);
        }
        finally
        {
            if (Directory.Exists(attempt)) Directory.Delete(attempt, recursive: true);
        }
    }

    /// <summary>
    /// The hash of the draft waiting by this name; none when no draft has it, or the name isn't a skill's. An approval
    /// and a keep ask it first, so neither reaches a folder a name like that would point at.
    /// </summary>
    public SkillDraftHash? HashOf(string name) => DraftFolder(name) is { } draft
        ? RunUnderLock(() => Directory.Exists(draft) ? SkillDraftHash.Of(name, draft) : null)
        : null;

    /// <summary>A step on the folder, a read or an upgrade, under the lock its changes take.</summary>
    private T RunUnderLock<T>(Func<T> read)
    {
        lock (_drafts) return read();
    }

    /// <summary>The folder a draft of this name waits in; none for a name that isn't a skill's.</summary>
    private string? DraftFolder(string name) =>
        SkillName.IsValid(name) ? Path.Combine(_skillsFolder, SkillFiles.DraftSkill(name)) : null;

    /// <summary>
    /// Reads the draft waiting by this name with its hash, in one step no new draft can land in, so what is read is the
    /// version the hash names; none when no draft has the name.
    /// </summary>
    public T? ReadDraft<T>(string name, Func<Skill, SkillDraftHash, T> read) where T : class
    {
        if (DraftFolder(name) is not { } draft) return null;

        lock (_drafts)
        {
            if (!Directory.Exists(draft)) return null;

            return read(SkillReader.Read(draft, SkillState.Drafted), SkillDraftHash.Of(name, draft));
        }
    }

    /// <summary>The drafts waiting in the skills folder, by name, for <c>/skills</c>.</summary>
    public IReadOnlyList<Skill> Drafts =>
        RunUnderLock(() => SkillsIn(Path.Combine(_skillsFolder, SkillFiles.DraftsFolder), SkillState.Drafted));

    /// <summary>A draft by this name waits in the folder, not yet approved or rejected.</summary>
    public bool IsDraft(string name) => DraftFolder(name) is { } draft && RunUnderLock(() => Directory.Exists(draft));

    /// <summary>A skill by this name is approved, read while no decision is moving one in.</summary>
    public bool IsApproved(string name) => RunUnderLock(() => Directory.Exists(ApprovedFolder(name)));

    /// <summary>The folder an approved skill of this name lives in.</summary>
    private string ApprovedFolder(string name) => Path.Combine(_skillsFolder, SkillFiles.ApprovedSkill(name));

    /// <summary>
    /// Approves the version of a draft this hash names: its folder moves up a level, replacing an approved skill of its
    /// name, so it is approved at once, for every chat. Refused when the draft waiting is another version.
    /// </summary>
    public SkillDecisionStatus Approve(string name, string? hash)
    {
        lock (_drafts)
        {
            var match = MatchOf(name, hash);
            if (match != SkillDecisionStatus.Decided) return match;

            string approved = ApprovedFolder(name);
            if (Directory.Exists(approved)) Directory.Delete(approved, recursive: true);
            Directory.Move(Path.Combine(_skillsFolder, SkillFiles.DraftSkill(name)), approved);
        }

        Reload();
        return SkillDecisionStatus.Decided;
    }

    /// <summary>
    /// Keeps the version of a draft this hash names for a chat: <paramref name="keep"/> is given its hash while no new
    /// draft of its name can be published. Refused when the draft waiting is another version.
    /// </summary>
    public SkillDecisionStatus Keep(string name, string? hash, Action<SkillDraftHash> keep)
    {
        lock (_drafts)
        {
            var match = MatchOf(name, hash);
            if (match == SkillDecisionStatus.Decided) keep(HashOf(name)!);
            return match;
        }
    }

    /// <summary>Rejects a draft, whichever version waits: its folder is deleted.</summary>
    public SkillDecisionStatus Reject(string name)
    {
        if (DraftFolder(name) is not { } draft) return SkillDecisionStatus.NoDraft;

        lock (_drafts)
        {
            if (!Directory.Exists(draft)) return SkillDecisionStatus.NoDraft;

            Directory.Delete(draft, recursive: true);
            return SkillDecisionStatus.Decided;
        }
    }

    /// <summary>A snapshot of the draft waiting by this name, while it is still the version kept.</summary>
    private Skill? SnapshotOfKept(string name, SkillDraftHash kept, string copy)
    {
        lock (_drafts)
        {
            if (HashOf(name) != kept) return null;

            SkillSnapshot.Cut(Path.Combine(_skillsFolder, SkillFiles.DraftSkill(name)), copy);
        }

        return SkillReader.Read(copy, SkillState.Drafted);
    }

    /// <summary>A snapshot of the approved skill by this name, as it is now; none once it is gone.</summary>
    private Skill? SnapshotOfApproved(string name, string copy)
    {
        lock (_drafts)
        {
            if (!IsApproved(name)) return null;

            SkillSnapshot.Cut(ApprovedFolder(name), copy);
        }

        return SkillReader.Read(copy, SkillState.Approved);
    }

    /// <summary>
    /// A proved draft, in its staging folder, takes the place of a waiting one of its name: the old moved aside into
    /// the staging folder, which goes with it, and the new moved in. If the new can't move in, the old stays.
    /// </summary>
    internal void Publish(string staging, string name, string replacedFolder)
    {
        string draft = Path.Combine(_skillsFolder, SkillFiles.DraftSkill(name));
        string replaced = Path.Combine(staging, replacedFolder);
        lock (_drafts)
        {
            bool movedAside = Directory.Exists(draft);
            if (movedAside) Directory.Move(draft, replaced);

            // The staging folder is deleted after a failure, so the old draft goes back before the failure is told.
            try
            {
                Directory.Move(Path.Combine(staging, name), draft);
            }
            catch when (movedAside)
            {
                Directory.Move(replaced, draft);
                throw;
            }
        }
    }

    /// <summary>
    /// Reads the approved skills again, for a skill dropped in by hand or changed on disk: reachable at once
    /// through the door, and listed in the next chat.
    /// </summary>
    public void Reload()
    {
        // Read and published under one lock, so a slower reload never puts back an older list.
        lock (_drafts) Approved = SkillsIn(_skillsFolder, SkillState.Approved);
        Changed?.Invoke();
    }

    /// <summary>
    /// Adds the seed's skills this folder lacks, under the lock, and reads the approved skills again; none when the
    /// version named isn't the seed's.
    /// </summary>
    public SkillSeeding? Upgrade(SkillSeed seed, int version)
    {
        var seeded = RunUnderLock(() => seed.Upgrade(_skillsFolder, version));
        if (seeded is not null) Reload();
        return seeded;
    }

    /// <summary>
    /// Whether a decision with this hash may go ahead: decided when it names the draft waiting, no draft when none
    /// waits, changed when the one waiting is another version or no hash, or too short a one, was given.
    /// </summary>
    private SkillDecisionStatus MatchOf(string name, string? hash) => HashOf(name) switch
    {
        null => SkillDecisionStatus.NoDraft,
        var waiting when waiting.IsNamedBy(hash) => SkillDecisionStatus.Decided,
        _ => SkillDecisionStatus.Changed
    };

    /// <summary>The library of this skills folder, proving drafts with this runner; empty with no folder.</summary>
    public static SkillLibrary Read(string skillsFolder, SkillRunner prover) => new(skillsFolder, prover);

    /// <summary>
    /// The library of this skills folder, read when first asked for, a folder with no skill yet seeded first; none has
    /// no skills.
    /// </summary>
    public static Lazy<ISkillLibrary> ReadWhenNeeded(string? skillsFolder, SkillRunner prover,
        SkillSeed? seed = null) =>
        new(() =>
        {
            if (skillsFolder is not null) seed?.PlantUntilSeeded(skillsFolder);
            return Read(skillsFolder ?? "", prover);
        });

    /// <inheritdoc />
    public Task<IReadOnlyList<Skill>> DraftsAsync(CancellationToken cancellationToken) => Task.FromResult(Drafts);

    /// <inheritdoc />
    public Task<SkillDraftHash?> HashOfAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult(HashOf(name));

    /// <inheritdoc />
    public Task<T?> ReadDraftAsync<T>(string name, Func<Skill, SkillDraftHash, T> read,
        CancellationToken cancellationToken) where T : class =>
        Task.FromResult(ReadDraft(name, read));

    /// <inheritdoc />
    public Task<SkillAnswer> DraftAsync(SkillDraft draft, CancellationToken cancellationToken) =>
        Task.FromResult(new SkillDrafting(this, _prover).Draft(draft, cancellationToken));

    /// <inheritdoc />
    public Task<SkillDecisionStatus> ApproveAsync(string name, string? hash, CancellationToken cancellationToken) =>
        Task.FromResult(Approve(name, hash));

    /// <inheritdoc />
    public Task<SkillDecisionStatus> KeepAsync(string name, string? hash, Action<SkillDraftHash> keep,
        CancellationToken cancellationToken) =>
        Task.FromResult(Keep(name, hash, keep));

    /// <inheritdoc />
    public Task<SkillDecisionStatus> RejectAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult(Reject(name));

    /// <inheritdoc />
    public Task<T> UseAsync<T>(string name, IReadOnlyDictionary<string, SkillDraftHash> ownDrafts,
        Func<Skill?, T> use, CancellationToken cancellationToken) =>
        Task.FromResult(Use(name, ownDrafts, use));

    /// <inheritdoc />
    public Task ReloadAsync(CancellationToken cancellationToken)
    {
        Reload();
        return Task.CompletedTask;
    }

    /// <summary>
    /// The skills in a folder, by name: every folder holding a <c>SKILL.md</c>, the drafts folder left out; a skill
    /// that won't read is logged and left out.
    /// </summary>
    private static IReadOnlyList<Skill> SkillsIn(string folder, SkillState state) =>
        [.. SkillFolders.In(folder).Select(skill => ReadOrLeaveOut(skill, state)).OfType<Skill>()];

    /// <summary>The skill in this folder, or none when it won't read, its reason logged.</summary>
    private static Skill? ReadOrLeaveOut(string folder, SkillState state)
    {
        try
        {
            return SkillReader.Read(folder, state);
        }
        catch (SkillRefusedException refused)
        {
            var leftOut = new SkillLeftOutHoles(folder, refused.Message);
            Log.Log(LogLevel.Warning, SkillLogMessage.SkillLeftOut, leftOut);
            return null;
        }
    }
}
