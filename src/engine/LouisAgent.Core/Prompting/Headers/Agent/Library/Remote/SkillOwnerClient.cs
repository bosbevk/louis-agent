using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Library;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Replies.Skills.Library;
using LouisAgent.SessionStream.Wire.Requests.Skills;

namespace LouisAgent.Core.Prompting.Headers.Agent.Library.Remote;

/// <summary>
/// The skills' owner, asked over its routes: one call per question, each answer a whole value. An owner that can't
/// be reached, or answers what no route answers, is a refusal that says so, never a guess.
/// </summary>
/// <param name="http">A client on the owner's address that sends the agent's key.</param>
internal sealed class SkillOwnerClient(HttpClient http)
{
    /// <summary>The tag of the approved list last read, so an unchanged list costs no body.</summary>
    private string? _tag;

    /// <summary>The approved skills when they changed since the last read; none when they are the same.</summary>
    public async Task<SkillListReply?> ApprovedIfChangedAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "v1/skills");
        if (_tag is not null) request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(_tag));
        using var reply = await SendAsync(request, cancellationToken);
        if (reply.StatusCode == HttpStatusCode.NotModified) return null;

        var list = await ReadAsync<SkillListReply>(reply, cancellationToken);
        _tag = reply.Headers.ETag?.ToString();
        return list;
    }

    /// <summary>The drafts waiting, each whole with its hash.</summary>
    public async Task<SkillListReply> DraftsAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "v1/skills/drafts");
        using var reply = await SendAsync(request, cancellationToken);
        return await ReadAsync<SkillListReply>(reply, cancellationToken);
    }

    /// <summary>The draft waiting by this name with its hash; none when no draft has it.</summary>
    public async Task<SkillFilesReply?> DraftAsync(string name, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"v1/skills/drafts/{Uri.EscapeDataString(name)}");
        using var reply = await SendAsync(request, cancellationToken, HttpStatusCode.NotFound);
        if (reply.StatusCode == HttpStatusCode.NotFound) return null;

        return await ReadAsync<SkillFilesReply>(reply, cancellationToken);
    }

    /// <summary>The owner's answer to a draft: proved and kept, or why not.</summary>
    public async Task<SkillDraftedReply> PostDraftAsync(SkillDraftRequest draft, CancellationToken cancellationToken)
    {
        // A request is read with ASP.NET's own JSON defaults, as every route of the API reads one; only its replies
        // are the sessions API's snake case.
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/skills/drafts")
        {
            Content = JsonContent.Create(draft)
        };
        using var reply = await SendAsync(request, cancellationToken);
        return await ReadAsync<SkillDraftedReply>(reply, cancellationToken);
    }

    /// <summary>A decision about the version of a draft its hash names, or why it wasn't taken.</summary>
    public async Task<SkillDecidedReply> DecideAsync(string name, SkillDecisionRequest decision,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"v1/skills/drafts/{Uri.EscapeDataString(name)}/decide")
        { Content = JsonContent.Create(decision) };
        using var reply = await SendAsync(request, cancellationToken, HttpStatusCode.NotFound,
            HttpStatusCode.Conflict);
        return reply.StatusCode switch
        {
            HttpStatusCode.NotFound => new SkillDecidedReply(SkillDecisionStatus.NoDraft, null),
            HttpStatusCode.Conflict => new SkillDecidedReply(SkillDecisionStatus.Changed, null),
            _ => await ReadAsync<SkillDecidedReply>(reply, cancellationToken)
        };
    }

    /// <summary>
    /// A snapshot of the version of this skill a chat may run, the approved one or the draft in the version its hash
    /// names; none when there is none.
    /// </summary>
    public async Task<SkillFilesReply?> SnapshotAsync(string name, string? kept, CancellationToken cancellationToken)
    {
        string path = $"v1/skills/{Uri.EscapeDataString(name)}/snapshot";
        if (kept is not null) path = $"{path}?kept={Uri.EscapeDataString(kept)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        using var reply = await SendAsync(request, cancellationToken, HttpStatusCode.NotFound);
        if (reply.StatusCode == HttpStatusCode.NotFound) return null;

        return await ReadAsync<SkillFilesReply>(reply, cancellationToken);
    }

    /// <summary>Asks the owner to read its approved skills again.</summary>
    public async Task ReloadAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/skills/reload");
        using var _ = await SendAsync(request, cancellationToken);
    }

    /// <summary>
    /// Sends the request; a failure to reach the owner, or an answer that is neither a success nor one of these, is a
    /// refusal that says why. The caller's own cancellation still comes through as itself.
    /// </summary>
    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken,
        params HttpStatusCode[] expected)
    {
        HttpResponseMessage reply;
        try
        {
            reply = await http.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException &&
                                   !cancellationToken.IsCancellationRequested)
        {
            throw Unreachable(ex.Message, outcomeUnknown: !NeverConnected(ex));
        }

        if (reply.IsSuccessStatusCode || reply.StatusCode == HttpStatusCode.NotModified ||
            expected.Contains(reply.StatusCode))
            return reply;

        reply.Dispose();
        // A request turned away, for its key or its shape, did nothing; one the owner failed on may have.
        throw Unreachable($"{(int)reply.StatusCode} {reply.ReasonPhrase}",
            outcomeUnknown: reply.StatusCode >= HttpStatusCode.InternalServerError);
    }

    /// <summary>Whether there was never a connection to send the request on, so the owner never saw it.</summary>
    private static bool NeverConnected(Exception failure) =>
        failure is HttpRequestException
        {
            HttpRequestError: HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError
            or HttpRequestError.SecureConnectionError
        };

    /// <summary>The answer's body as this record; one that isn't is a refusal too.</summary>
    private static async Task<T> ReadAsync<T>(HttpResponseMessage reply, CancellationToken cancellationToken) =>
        await reply.Content.ReadFromJsonAsync<T>(SessionJson.SnakeCase, cancellationToken) ??
        throw Unreachable(reply.ReasonPhrase ?? "", outcomeUnknown: true);

    /// <summary>
    /// The refusal for an owner that couldn't be reached, in words for the model, and whether it may have done what it
    /// was asked all the same.
    /// </summary>
    private static SkillRefusedException Unreachable(string reason, bool outcomeUnknown)
    {
        var unreachable = new SkillsUnreachableHoles(reason);
        return new SkillRefusedException(MessageText.Format(SkillToolMessage.SkillsUnreachable, unreachable))
        {
            OutcomeUnknown = outcomeUnknown
        };
    }
}
