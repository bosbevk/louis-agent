using System.Security.Cryptography;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Approvals;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Messages.Holes.Drafts;
using LouisAgent.Core.Messages.Holes.Drafts.Decisions;
using LouisAgent.Core.Prompting.Headers.Agent;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Seeding;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Wire;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Replies.Skills.Library;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using Microsoft.AspNetCore.Http.HttpResults;
using ListAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<
        LouisAgent.SessionStream.Wire.Replies.Skills.Library.SkillListReply>,
    Microsoft.AspNetCore.Http.HttpResults.StatusCodeHttpResult>;
using FilesAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<
        LouisAgent.SessionStream.Wire.Replies.Skills.Library.SkillFilesReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using SeededAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<
        LouisAgent.SessionStream.Wire.Replies.Skills.Library.SkillSeededReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using DecidedAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<
        LouisAgent.SessionStream.Wire.Replies.Skills.Library.SkillDecidedReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Endpoints.Skills;

/// <summary>
/// The skills routes as named methods, each asking the library this API owns, so a decision another host takes holds
/// to the version its hash names, and what it runs is a snapshot cut by the owner.
/// </summary>
/// <remarks>
/// Remote Facade (Fowler): each route hands a whole value at once, a skill's every file with its hash, so a host
/// across the network makes one call where the library takes several steps under its lock.
/// </remarks>
/// <seealso href="https://martinfowler.com/eaaCatalog/remoteFacade.html">Fowler: Remote Facade</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
internal sealed class SkillHandlers
{
    /// <summary>A host asking for an approved skill keeps no draft.</summary>
    private static readonly IReadOnlyDictionary<string, SkillDraftHash> NoDrafts =
        new Dictionary<string, SkillDraftHash>();

    /// <summary>
    /// The approved skills, each whole, tagged by what they hold; asked with the tag it has, a host gets 304 and
    /// nothing else.
    /// </summary>
    public async Task<ListAnswer> GetApproved(AgentEngine engine, HttpContext http, CancellationToken cancellationToken)
    {
        var library = engine.Skills;
        var skills = new List<SkillFilesReply>();
        foreach (var approved in library.Approved)
        {
            var files = await library.UseAsync(approved.Name, NoDrafts,
                skill => skill is null ? null : SkillFolderFiles.Of(skill, hash: null), cancellationToken);
            if (files is not null) skills.Add(files);
        }

        var list = new SkillListReply(skills);
        string tag = TagOf(list);
        if (http.Request.Headers.IfNoneMatch.Contains(tag))
            return TypedResults.StatusCode(StatusCodes.Status304NotModified);

        http.Response.Headers.ETag = tag;
        return TypedResults.Json(list, SessionJson.SnakeCase);
    }

    /// <summary>The drafts waiting, each whole with the hash of its version.</summary>
    public async Task<JsonHttpResult<SkillListReply>> GetDrafts(AgentEngine engine,
        CancellationToken cancellationToken)
    {
        var library = engine.Skills;
        var drafts = new List<SkillFilesReply>();
        foreach (var draft in await library.DraftsAsync(cancellationToken))
        {
            var files = await library.ReadDraftAsync(draft.Name, SkillFolderFiles.Of, cancellationToken);
            if (files is not null) drafts.Add(files);
        }

        var list = new SkillListReply(drafts);
        return TypedResults.Json(list, SessionJson.SnakeCase);
    }

    /// <summary>The draft waiting by this name, whole, with the hash of that version; 404 when none waits.</summary>
    public async Task<FilesAnswer> GetDraft(string name, AgentEngine engine, CancellationToken cancellationToken)
    {
        var files = await engine.Skills.ReadDraftAsync(name, SkillFolderFiles.Of, cancellationToken);
        if (files is null) return NoDraft(name);

        return TypedResults.Json(files, SessionJson.SnakeCase);
    }

    /// <summary>A skill a host's model drafted, proved and kept here, or refused in words for the model.</summary>
    public async Task<JsonHttpResult<SkillDraftedReply>> Draft(SkillDraftRequest request, AgentEngine engine,
        CancellationToken cancellationToken)
    {
        // The host that asked keeps the audit of this draft, so it is told when the example was cut off here.
        using var effect = EffectOutcome.Watch();
        var answer = await engine.Skills.DraftAsync(SkillDraft.Of(request), cancellationToken);
        var drafted = new SkillDraftedReply(answer.Succeeded, answer.Text) { OutcomeUnknown = effect.IsUnknown };
        return TypedResults.Json(drafted, SessionJson.SnakeCase);
    }

    /// <summary>
    /// A person's decision about the version of a draft its hash names: 400 for no decision, 404 for a name no draft
    /// has, 409 for a version that isn't the one waiting.
    /// </summary>
    public async Task<DecidedAnswer> Decide(string name, SkillDecisionRequest request, AgentEngine engine,
        CancellationToken cancellationToken)
    {
        if (!SettingChoice.TryParse(request.Decision, out SkillDecision? named) || named is not { } decision)
            return ApiErrors.BadRequest(MessageText.Format(ApiApprovalText.SkillDecisionMissing));

        var library = engine.Skills;
        SkillDraftHash? kept = null;
        var status = decision switch
        {
            SkillDecision.Approved => await library.ApproveAsync(name, request.Hash, cancellationToken),
            SkillDecision.Rejected => await library.RejectAsync(name, cancellationToken),
            _ => await library.KeepAsync(name, request.Hash, hash => kept = hash, cancellationToken)
        };
        return status switch
        {
            SkillDecisionStatus.Decided => TypedResults.Json(new SkillDecidedReply(status, kept?.Value),
                SessionJson.SnakeCase),
            SkillDecisionStatus.NoDraft => NoDraft(name),
            _ => Changed(name)
        };
    }

    /// <summary>
    /// A snapshot of the version of this skill a chat may run: the approved one, or the draft only in the version its
    /// hash names; 404 when there is none.
    /// </summary>
    public async Task<FilesAnswer> GetSnapshot(string name, string? kept, AgentEngine engine,
        CancellationToken cancellationToken)
    {
        var keptHash = kept is null ? null : new SkillDraftHash(kept);
        var ownDrafts = keptHash is null
            ? NoDrafts
            : new Dictionary<string, SkillDraftHash> { [name] = keptHash };
        var files = await engine.Skills.UseAsync(name, ownDrafts, skill => FilesOf(skill, keptHash),
            cancellationToken);
        if (files is not null) return TypedResults.Json(files, SessionJson.SnakeCase);

        var missing = new NoSkillToRunHoles(name);
        return ApiErrors.NotFound(MessageText.Format(ApiApprovalText.NoSkillToRun, missing));
    }

    /// <summary>A snapshot's files, with the hash it was kept by when it is that draft; none for no skill.</summary>
    private static SkillFilesReply? FilesOf(Skill? skill, SkillDraftHash? kept) => skill switch
    {
        null => null,
        { State: SkillState.Drafted } => SkillFolderFiles.Of(skill, kept),
        _ => SkillFolderFiles.Of(skill, hash: null)
    };

    /// <summary>Reads the approved skills again, for a skill changed by hand in the folder.</summary>
    public async Task<NoContent> Reload(AgentEngine engine, CancellationToken cancellationToken)
    {
        await engine.Skills.ReloadAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// An upgrade to the seed's version: the seed's skills the folder lacks, added and approved; 404 for an API that
    /// owns no seed, 409 for a version the seed isn't.
    /// </summary>
    public SeededAnswer Seed(SkillSeedRequest request, AgentEngine engine, AgentHostContext host)
    {
        if (host.Agent.SkillsSeedDirectory is not { } seed)
            return ApiErrors.NotFound(MessageText.Format(ApiApprovalText.NoSkillSeed));
        if (engine.Skills is not SkillLibrary owner)
            return ApiErrors.NotFound(MessageText.Format(ApiApprovalText.NoSkillSeed));

        var seeded = owner.Upgrade(new SkillSeed(seed), request.Version);
        if (seeded is null)
        {
            var notThisVersion = new NotTheSeedsVersionHoles(request.Version);
            return ApiErrors.Conflict(MessageText.Format(ApiApprovalText.NotTheSeedsVersion, notThisVersion));
        }

        var reply = new SkillSeededReply(seeded.Added, seeded.Kept);
        return TypedResults.Json(reply, SessionJson.SnakeCase);
    }

    /// <summary>The tag of a list: a hash of what it holds, quoted as HTTP writes one.</summary>
    private static string TagOf(SkillListReply list)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(list, SessionJson.SnakeCase);
        return $"\"{Convert.ToHexStringLower(SHA256.HashData(body))}\"";
    }

    /// <summary>The 404 for a name no draft has.</summary>
    private static JsonHttpResult<LouisAgent.Api.Contracts.ApiError> NoDraft(string name)
    {
        var missing = new NoDraftNamedHoles(name);
        return ApiErrors.NotFound(MessageText.Format(UserText.NoDraftNamed, missing));
    }

    /// <summary>The 409 for a draft that isn't the version the decision named.</summary>
    private static JsonHttpResult<LouisAgent.Api.Contracts.ApiError> Changed(string name)
    {
        var changed = new DraftChangedHoles(name);
        return ApiErrors.Conflict(MessageText.Format(UserText.DraftChanged, changed));
    }
}
