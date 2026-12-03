using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Running;
using LouisAgent.SessionStream.Wire.Replies.Skills;

namespace LouisAgent.Core.Prompting.Headers.Agent.Library;

/// <summary>
/// The skills an engine can use and the drafts waiting for a person, wherever they are kept. Every change to a skill,
/// and every decision that holds for one version of it, goes through here, so only the skills' owner makes them.
/// </summary>
/// <remarks>
/// Proxy. One process owns the skills folder; on it this is the folder's library itself, and on every other host a
/// stand-in that asks the owner, so two processes never decide on the same folder at once.
/// </remarks>
/// <seealso href="https://refactoring.guru/design-patterns/proxy">Refactoring.Guru: Proxy</seealso>
public interface ISkillLibrary
{
    /// <summary>The approved skills, by name, as last read.</summary>
    IReadOnlyList<Skill> Approved { get; }

    /// <summary>The approved skills changed, by an approval or a reload: the door's listing is different.</summary>
    event Action? Changed;

    /// <summary>The drafts waiting, by name, for <c>/skills</c>.</summary>
    Task<IReadOnlyList<Skill>> DraftsAsync(CancellationToken cancellationToken);

    /// <summary>The hash of the draft waiting by this name; none when no draft has it.</summary>
    Task<SkillDraftHash?> HashOfAsync(string name, CancellationToken cancellationToken);

    /// <summary>Reads the draft waiting by this name with the hash of that very version; none with no draft.</summary>
    Task<T?> ReadDraftAsync<T>(string name, Func<Skill, SkillDraftHash, T> read, CancellationToken cancellationToken)
        where T : class;

    /// <summary>Proves a skill the model drafted and, when clean, makes it the draft waiting by its name.</summary>
    Task<SkillAnswer> DraftAsync(SkillDraft draft, CancellationToken cancellationToken);

    /// <summary>Approves the version of a draft this hash names, for every chat.</summary>
    Task<SkillDecisionStatus> ApproveAsync(string name, string? hash, CancellationToken cancellationToken);

    /// <summary>Keeps the version of a draft this hash names for one chat, its hash handed to the chat.</summary>
    Task<SkillDecisionStatus> KeepAsync(string name, string? hash, Action<SkillDraftHash> keep,
        CancellationToken cancellationToken);

    /// <summary>Rejects the draft waiting by this name, whichever version it is.</summary>
    Task<SkillDecisionStatus> RejectAsync(string name, CancellationToken cancellationToken);

    /// <summary>
    /// Uses the skill a chat may use by this name, or none: an approved one, or a draft only in the version the chat
    /// kept.
    /// </summary>
    Task<T> UseAsync<T>(string name, IReadOnlyDictionary<string, SkillDraftHash> ownDrafts, Func<Skill?, T> use,
        CancellationToken cancellationToken);

    /// <summary>Reads the approved skills again, for one dropped in or changed by hand.</summary>
    Task ReloadAsync(CancellationToken cancellationToken);
}
