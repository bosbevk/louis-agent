using System.Globalization;
using System.Net;
using LouisAgent.SiteNow.Tests.Reading;
using LouisAgent.Testing;

namespace LouisAgent.SiteNow.Tests;

/// <summary>
/// Plays GitHub for the tests, with no network: it answers the raw files with copies of the real ones and the commits
/// a page at a time, or, once a test sets one, answers every call with a failure. A test can hold every call until it
/// lets them through, to ask the cache while a round is still out.
/// </summary>
internal sealed class FakeGitHub
{
    /// <summary>What each raw file's address ends with, and what a commits page's address holds.</summary>
    public const string TodoFile = "/bosbevk/louis-agent/main/TODO.md";

    public const string WorkLogFile = "/bosbevk/louis-agent/main/src/docs/work-log.md";
    public const string RoadmapFile = "/bosbevk/louis-agent/main/ROADMAP.md";
    public const string CommitsAddress = "https://api.github.com/repos/bosbevk/louis-agent/commits?";

    /// <summary>The query that asks for a page, as in <c>page=2</c>.</summary>
    private const string PageQuery = "page=";

    /// <summary>Starts with the real files and one page of one commit.</summary>
    public FakeGitHub() => Handler = new StubHandler(Answer);

    /// <summary>The stub that records every call.</summary>
    public StubHandler Handler { get; }

    /// <summary>Each page of commits, as GitHub's JSON, the first page first.</summary>
    public List<string> CommitPages { get; } = [Page(Commit("feat(f169.7): the last label", "2026-11-29T10:00:00Z"))];

    /// <summary>Each call's address, with the authorization it carried, if any, in the order they came.</summary>
    public List<(string Url, string? Authorization)> Authorizations { get; } = [];

    /// <summary>Set, every call is answered by it, or throws as a network that is down would.</summary>
    public Func<HttpResponseMessage>? Failure { get; set; }

    /// <summary>Set, it runs as each call is answered, as a test's clock moving while GitHub answers.</summary>
    public Action? WhileAnswering { get; set; }

    /// <summary>Set, every call waits until the test completes it, as a GitHub that is slow to answer would.</summary>
    public TaskCompletionSource? Hold { get; set; }

    /// <summary>
    /// Set, a held call waits for the test even once it is cancelled, as GitHub's answer can come a moment after a
    /// round was told to stop.
    /// </summary>
    public bool HoldOutlastsCancellation { get; set; }

    /// <summary>Done once a call is waiting on the hold, so the test knows a round is out.</summary>
    public TaskCompletionSource Held { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>How many rounds were read: each round asks for the TODO once.</summary>
    public int Rounds => Handler.Requests.Count(request => request.Url.EndsWith(TodoFile, StringComparison.Ordinal));

    /// <summary>A client over this fake, as a host would hand it to the reader, its calls held on a hold.</summary>
    public HttpClient Client() => new(new HeldCalls(this));

    /// <summary>A hold the test lets go of by hand, its waiters carried on off the test's own thread.</summary>
    public static TaskCompletionSource NewHold() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>A page of commits, as GitHub writes it.</summary>
    public static string Page(params string[] commits) => $"[{string.Join(",", commits)}]";

    /// <summary>
    /// One commit as GitHub writes it, with fields the reader doesn't use around the two it does, the message and
    /// the committer's date.
    /// </summary>
    public static string Commit(string message, string committed) =>
        $$"""
          {
            "sha": "4f1c2e",
            "commit": {
              "author": { "name": "Someone", "date": "2026-11-01T00:00:00Z" },
              "committer": { "name": "GitHub", "date": "{{committed}}" },
              "message": "{{message}}",
              "comment_count": 0
            },
            "parents": []
          }
          """;

    /// <summary>A server error, as GitHub answers when it is down.</summary>
    public static HttpResponseMessage ServerError() => new(HttpStatusCode.InternalServerError);

    /// <summary>A refusal because the hour's calls are spent, with when the limit resets.</summary>
    public static HttpResponseMessage LimitSpent(DateTimeOffset resetAt)
    {
        var refused = new HttpResponseMessage(HttpStatusCode.Forbidden);
        refused.Headers.Add("x-ratelimit-remaining", "0");
        refused.Headers.Add("x-ratelimit-reset", resetAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        return refused;
    }

    /// <summary>A failure when one is set; otherwise the file or the page the address asks for.</summary>
    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        string address = request.RequestUri!.ToString();
        Authorizations.Add((address, request.Headers.Authorization?.ToString()));
        WhileAnswering?.Invoke();
        if (Failure is not null) return Failure();

        string body = address switch
        {
            _ when address.EndsWith(TodoFile, StringComparison.Ordinal) => RepositoryCopies.Todo,
            _ when address.EndsWith(WorkLogFile, StringComparison.Ordinal) => RepositoryCopies.WorkLog,
            _ when address.EndsWith(RoadmapFile, StringComparison.Ordinal) => RepositoryCopies.Roadmap,
            _ when address.StartsWith(CommitsAddress, StringComparison.Ordinal) => CommitPages[PageOf(address) - 1],
            _ => throw new AssertionException($"The reader asked for an address GitHub doesn't serve: {address}")
        };
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
    }

    /// <summary>The page number a commits address asks for.</summary>
    private static int PageOf(string address) =>
        int.Parse(address[(address.LastIndexOf(PageQuery, StringComparison.Ordinal) + PageQuery.Length)..],
            CultureInfo.InvariantCulture);

    /// <summary>
    /// Stands in front of the stub and keeps each call waiting while the fake has a hold set. The call's own token
    /// still cancels the wait, so a round that is cancelled stops here as it would on a real network.
    /// </summary>
    private sealed class HeldCalls(FakeGitHub gitHub) : DelegatingHandler(gitHub.Handler)
    {
        /// <summary>
        /// Waits on the hold, if there is one, then lets the stub answer. A hold that outlasts a cancellation waits
        /// for the test whatever the token says, as an answer already on its way would.
        /// </summary>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (gitHub.Hold is { } hold)
            {
                gitHub.Held.TrySetResult();
                var released = gitHub.HoldOutlastsCancellation ? hold.Task : hold.Task.WaitAsync(cancellationToken);
                await released;
            }

            return await base.SendAsync(request, cancellationToken);
        }
    }
}
