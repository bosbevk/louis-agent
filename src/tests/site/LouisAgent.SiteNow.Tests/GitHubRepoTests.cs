using System.Net;
using LouisAgent.SiteNow.GitHub;
using LouisAgent.SiteNow.Reading;
using LouisAgent.SiteNow.Reading.Commits;
using LouisAgent.SiteNow.Tests.Reading;
using Microsoft.Extensions.Logging.Abstractions;

namespace LouisAgent.SiteNow.Tests;

/// <summary>
/// The reader of GitHub takes the three files from main as they are, and the commits of the last three weeks a page
/// at a time, each as its subject and its day. A spent rate limit says when it resets. GitHub is played by a fake.
/// </summary>
public class GitHubRepoTests
{
    /// <summary>The three weeks up to the day the copies were taken, from 10 November.</summary>
    private static readonly RecentDays Recent = RecentDays.For(RepositoryCopies.Taken);

    /// <summary>The token a host with one set reads GitHub with.</summary>
    private const string Token = "a-read-only-token";

    /// <summary>
    /// The two files come back as main holds them, and a round asks for nothing else: the work log holds the open
    /// items too, so the TODO is never read.
    /// </summary>
    [Test]
    public async Task TheTwoFiles_AreReadFromMain_AndNoTodo()
    {
        var gitHub = new FakeGitHub();

        var copy = await Unauthenticated(gitHub).ReadAsync(Recent, CancellationToken.None);

        var files = gitHub.Handler.Requests.Select(request => request.Url)
            .Where(url => !url.StartsWith(FakeGitHub.CommitsAddress, StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(files, Has.None.Contains("TODO.md"));
            Assert.That(copy.WorkLog, Is.EqualTo(RepositoryCopies.WorkLog));
            Assert.That(copy.Roadmap, Is.EqualTo(RepositoryCopies.Roadmap));
        });
    }

    /// <summary>
    /// A full page of a hundred asks for the next, and the page that isn't full is the last; every call asks for the
    /// commits on main since the three weeks began.
    /// </summary>
    [Test]
    public async Task TheCommits_ArePaged()
    {
        var gitHub = new FakeGitHub();
        string aStep = FakeGitHub.Commit("docs(f172): a step", "2026-11-28T08:00:00Z");
        string[] fullPage = [.. Enumerable.Repeat(aStep, 100)];
        gitHub.CommitPages.Clear();
        gitHub.CommitPages.Add(FakeGitHub.Page(fullPage));
        gitHub.CommitPages.Add(FakeGitHub.Page(FakeGitHub.Commit("fix(fx306): the last one", "2026-11-10T00:00:38Z")));

        var copy = await Unauthenticated(gitHub).ReadAsync(Recent, CancellationToken.None);

        var pages = gitHub.Handler.Requests.Select(request => request.Url)
            .Where(url => url.StartsWith(FakeGitHub.CommitsAddress, StringComparison.Ordinal)).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(copy.Commits, Has.Count.EqualTo(101));
            Assert.That(pages, Is.EqualTo(new[]
            {
                $"{FakeGitHub.CommitsAddress}sha=main&since=2026-11-10T00:00:00Z&per_page=100&page=1",
                $"{FakeGitHub.CommitsAddress}sha=main&since=2026-11-10T00:00:00Z&per_page=100&page=2"
            }));
        });
    }

    /// <summary>
    /// If GitHub kept sending full pages, a round stops at its bound and keeps every commit it read.
    /// </summary>
    [Test]
    public async Task TheCommits_StopAtTheBound_KeepingWhatWasRead()
    {
        var gitHub = new FakeGitHub();
        string aStep = FakeGitHub.Commit("docs(f172): a step", "2026-11-28T08:00:00Z");
        string fullPage = FakeGitHub.Page([.. Enumerable.Repeat(aStep, 100)]);
        gitHub.CommitPages.Clear();
        gitHub.CommitPages.AddRange(Enumerable.Repeat(fullPage, GitHubRepo.MostCommitPages + 1));

        var copy = await Unauthenticated(gitHub).ReadAsync(Recent, CancellationToken.None);

        int pagesAsked = gitHub.Handler.Requests.Count(request => IsApiCall(request.Url));
        Assert.Multiple(() =>
        {
            Assert.That(pagesAsked, Is.EqualTo(GitHubRepo.MostCommitPages));
            Assert.That(copy.Commits, Has.Count.EqualTo(GitHubRepo.MostCommitPages * 100));
        });
    }

    /// <summary>
    /// A commit's subject is its message's first line, and its day is the committer's date in UTC, so a commit made
    /// late on the 29th two hours behind UTC falls on the 30th.
    /// </summary>
    [Test]
    public async Task ACommit_IsItsFirstLine_OnItsDayInUtc()
    {
        var gitHub = new FakeGitHub();
        gitHub.CommitPages[0] = FakeGitHub.Page(
            FakeGitHub.Commit("feat(f172.7): read live\\n\\nThe body says more.", "2026-11-29T23:30:00-02:00"));

        var copy = await Unauthenticated(gitHub).ReadAsync(Recent, CancellationToken.None);

        var readLive = new Commit("feat(f172.7): read live", new DateOnly(2026, 11, 30));
        Assert.That(copy.Commits, Is.EqualTo(new[] { readLive }));
    }

    /// <summary>A refusal with no calls left says when the limit resets.</summary>
    [Test]
    public void ASpentLimit_SaysWhenItResets()
    {
        var resetAt = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
        var gitHub = new FakeGitHub { Failure = () => FakeGitHub.LimitSpent(resetAt) };

        var spent = Assert.ThrowsAsync<GitHubLimitedException>(() =>
            Unauthenticated(gitHub).ReadAsync(Recent, CancellationToken.None));

        Assert.That(spent.Limit.ResetAt, Is.EqualTo(resetAt));
    }

    /// <summary>A refusal that still has calls left is a plain failure, not a spent limit.</summary>
    [Test]
    public void AForbiddenWithCallsLeft_IsAPlainFailure()
    {
        var gitHub = new FakeGitHub { Failure = () => new HttpResponseMessage(HttpStatusCode.Forbidden) };

        var failed = Assert.ThrowsAsync(Is.TypeOf<HttpRequestException>(), () =>
            Unauthenticated(gitHub).ReadAsync(Recent, CancellationToken.None));

        Assert.That(failed, Is.Not.Null);
    }

    /// <summary>
    /// With a token, every call to the REST API carries it as a bearer token, and no raw file call does: a raw file
    /// needs none, and the token goes nowhere it isn't needed.
    /// </summary>
    [Test]
    public async Task WithAToken_OnlyTheApiCallsCarryIt()
    {
        var gitHub = new FakeGitHub();

        await WithAToken(gitHub).ReadAsync(Recent, CancellationToken.None);

        var api = gitHub.Authorizations.Where(call => IsApiCall(call.Url));
        var raw = gitHub.Authorizations.Where(call => !IsApiCall(call.Url));
        Assert.Multiple(() =>
        {
            Assert.That(api.Select(call => call.Authorization), Is.EqualTo(new[] { $"Bearer {Token}" }));
            Assert.That(raw.Select(call => call.Authorization), Has.Exactly(2).Null);
        });
    }

    /// <summary>Without a token, no call carries one, and GitHub is read as anyone reads it.</summary>
    [Test]
    public async Task WithoutAToken_NoCallCarriesOne()
    {
        var gitHub = new FakeGitHub();

        await Unauthenticated(gitHub).ReadAsync(Recent, CancellationToken.None);

        Assert.That(gitHub.Authorizations.Select(call => call.Authorization), Has.Exactly(3).Null);
    }

    /// <summary>
    /// A refusal the token was sent with says nothing of the token: the failure's words reach the host's log.
    /// </summary>
    [Test]
    public void AFailureWithAToken_DoesNotSayTheToken()
    {
        var refused = new FakeGitHub { Failure = () => new HttpResponseMessage(HttpStatusCode.Unauthorized) };

        var failed = Assert.ThrowsAsync<HttpRequestException>(() =>
            WithAToken(refused).ReadAsync(Recent, CancellationToken.None));

        Assert.That(failed!.ToString(), Does.Not.Contain(Token));
    }

    /// <summary>A call to the REST API, where the commits are; every other call is for a raw file.</summary>
    private static bool IsApiCall(string url) => url.StartsWith(FakeGitHub.CommitsAddress, StringComparison.Ordinal);

    /// <summary>A reader with no token, as a host with none set has.</summary>
    private static GitHubRepo Unauthenticated(FakeGitHub gitHub) =>
        new(gitHub.Client(), NullLogger<GitHubRepo>.Instance);

    /// <summary>A reader with a read-only token set, as a host with one in its settings has.</summary>
    private static GitHubRepo WithAToken(FakeGitHub gitHub)
    {
        var withToken = new NowOptions { GitHubToken = Token };
        var reader = new GitHubRepo(gitHub.Client(), NullLogger<GitHubRepo>.Instance) { Options = withToken };
        return reader;
    }
}
