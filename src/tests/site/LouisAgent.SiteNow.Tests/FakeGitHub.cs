using System.Globalization;
using System.Net;
using LouisAgent.Testing;

namespace LouisAgent.SiteNow.Tests;

/// <summary>Plays GitHub's public commits API for offline /now tests.</summary>
internal sealed class FakeGitHub
{
    public const string CommitsAddress = "https://api.github.com/repos/bosbevk/louis-agent/commits?";
    private const string PageQuery = "page=";

    public FakeGitHub() => Handler = new StubHandler(Answer);

    public StubHandler Handler { get; }
    public List<string> CommitPages { get; } = [Page(Commit("feat(f169.7): the last label", "2026-11-29T10:00:00Z"))];
    public List<(string Url, string? Authorization)> Authorizations { get; } = [];
    public Func<HttpResponseMessage>? Failure { get; set; }
    public Action? WhileAnswering { get; set; }
    public TaskCompletionSource? Hold { get; set; }
    public bool HoldOutlastsCancellation { get; set; }
    public TaskCompletionSource Held { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public int Rounds => Handler.Requests.Count(request => IsFirstPage(request.Url));

    public HttpClient Client() => new(new HeldCalls(this));
    public static TaskCompletionSource NewHold() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    public static string Page(params string[] commits) => $"[{string.Join(",", commits)}]";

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

    public static HttpResponseMessage ServerError() => new(HttpStatusCode.InternalServerError);

    public static HttpResponseMessage LimitSpent(DateTimeOffset resetAt)
    {
        var refused = new HttpResponseMessage(HttpStatusCode.Forbidden);
        refused.Headers.Add("x-ratelimit-remaining", "0");
        refused.Headers.Add("x-ratelimit-reset", resetAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        return refused;
    }

    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        string address = request.RequestUri!.ToString();
        Authorizations.Add((address, request.Headers.Authorization?.ToString()));
        WhileAnswering?.Invoke();
        if (Failure is not null) return Failure();
        if (!address.StartsWith(CommitsAddress, StringComparison.Ordinal))
            throw new AssertionException($"The GitHub reader asked for a non-commit address: {address}");

        int page = PageOf(address);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(CommitPages[page - 1])
        };
    }

    private static bool IsFirstPage(string address) =>
        address.StartsWith(CommitsAddress, StringComparison.Ordinal) &&
        address.EndsWith("&page=1", StringComparison.Ordinal);

    private static int PageOf(string address) =>
        int.Parse(address[(address.LastIndexOf(PageQuery, StringComparison.Ordinal) + PageQuery.Length)..],
            CultureInfo.InvariantCulture);

    private sealed class HeldCalls(FakeGitHub gitHub) : DelegatingHandler(gitHub.Handler)
    {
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
