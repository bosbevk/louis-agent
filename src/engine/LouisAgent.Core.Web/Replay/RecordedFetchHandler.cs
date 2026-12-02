using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Web.Replay.Keys;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Web.Replay.Answers;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Web.Abstractions.Messages;
using LouisAgent.Core.Web.Abstractions.Messages.Holes.Replay;

namespace LouisAgent.Core.Web.Replay;

/// <summary>
/// The fetcher's handler, recorded or replayed, by <see cref="ReplayTrial.Current"/> on each request. It sits outside
/// the SSRF guard, so a recording's request still meets the connect-time check. No trial passes through. Record sends
/// the request, buffers the body (up to the host's page size), saves the <see cref="ReplayResponse"/> under the
/// method and address, and returns the response, whose buffered content reads again;
/// each redirect hop arrives as its own request, so each is its own recording. Only an answer is recorded: a network
/// error, a timeout, a body over the limit and a connect-time refusal propagate unrecorded, and in a replay that
/// request is a miss. Replay never calls the inner handler and answers a miss with <see
/// cref="WebToolMessage.ReplayMiss"/> (ADR 0005).
/// </summary>
/// <param name="store">Where the answers are saved and read back.</param>
/// <param name="limits">The host's web limits, whose page size is the most a recorded body may weigh.</param>
public sealed class RecordedFetchHandler(ReplayStore store, WebLimits limits) : DelegatingHandler
{
    /// <summary>Passes the request through with no trial; otherwise records it or answers from the recording.</summary>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (ReplayTrial.Current is not { } trial) return await base.SendAsync(request, cancellationToken);

        var key = new FetchKey(request.Method.Method, request.RequestUri!.AbsoluteUri);
        var ask = ReplayAsk.Of(ReplayKind.Fetch, key);
        return trial.Replaying
            ? await ReplayAsync(trial.Of, ask, request, cancellationToken)
            : await RecordAsync(trial.Of, ask, request, cancellationToken);
    }

    /// <summary>
    /// Sends the request, reads its body up to the host's page size, and saves the answer; a body over it, or a
    /// failure, is let go unsaved.
    /// </summary>
    private async Task<HttpResponseMessage> RecordAsync(string trial, ReplayAsk ask, HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        try
        {
            await response.Content.LoadIntoBufferAsync(limits.PageBytes, cancellationToken);
            await store.SaveAnswerAsync(trial, ask, await ReplayResponse.OfAsync(response, cancellationToken),
                cancellationToken);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    /// <summary>Answers from the recording, never the network; a request that wasn't recorded is a miss.</summary>
    private async Task<HttpResponseMessage> ReplayAsync(string trial, ReplayAsk ask, HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (await store.FindAsync<ReplayResponse>(trial, ask, cancellationToken) is not { } recorded)
        {
            var miss = new ReplayMissHoles(request.RequestUri!.AbsoluteUri);
            throw new HttpRequestException(MessageText.Format(WebToolMessage.ReplayMiss, miss));
        }

        return recorded.OrThrow(error => new HttpRequestException(error)).ToResponse(request);
    }
}
