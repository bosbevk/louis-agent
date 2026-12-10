using System.Net;
using LouisAgent.SiteNow.GitHub;
using LouisAgent.SiteNow.Reading;
using LouisAgent.SiteNow.Reading.Commits;
using Microsoft.Extensions.Logging.Abstractions;

namespace LouisAgent.SiteNow.Tests;

public class GitHubRepoTests
{
    private static readonly RecentDays Recent = RecentDays.For(new DateOnly(2026, 11, 30));
    private const string Token = "a-read-only-token";

    [Test]
    public async Task TheCommits_ArePaged()
    {
        var gitHub = new FakeGitHub();
        string aStep = FakeGitHub.Commit("docs(f172): a step", "2026-11-28T08:00:00Z");
        gitHub.CommitPages.Clear();
        gitHub.CommitPages.Add(FakeGitHub.Page([.. Enumerable.Repeat(aStep, 100)]));
        gitHub.CommitPages.Add(FakeGitHub.Page(FakeGitHub.Commit("fix(fx306): the last one", "2026-11-10T00:00:38Z")));

        var commits = await Reader(gitHub).ReadCommitsAsync(Recent.Start, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(commits, Has.Count.EqualTo(101));
            Assert.That(gitHub.Handler.Requests.Select(request => request.Url), Is.EqualTo(new[]
            {
                $"{FakeGitHub.CommitsAddress}sha=main&since=2026-11-10T00:00:00Z&per_page=100&page=1",
                $"{FakeGitHub.CommitsAddress}sha=main&since=2026-11-10T00:00:00Z&per_page=100&page=2"
            }));
        });
    }

    [Test]
    public async Task TheCommits_StopAtTheBound_KeepingWhatWasRead()
    {
        var gitHub = new FakeGitHub();
        string aStep = FakeGitHub.Commit("docs(f172): a step", "2026-11-28T08:00:00Z");
        string fullPage = FakeGitHub.Page([.. Enumerable.Repeat(aStep, 100)]);
        gitHub.CommitPages.Clear();
        gitHub.CommitPages.AddRange(Enumerable.Repeat(fullPage, GitHubRepo.MostCommitPages));

        var commits = await Reader(gitHub).ReadCommitsAsync(Recent.Start, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(gitHub.Handler.Requests, Has.Count.EqualTo(GitHubRepo.MostCommitPages));
            Assert.That(commits, Has.Count.EqualTo(GitHubRepo.MostCommitPages * 100));
        });
    }

    [Test]
    public async Task ACommit_IsItsFirstLine_OnItsDayInUtc()
    {
        var gitHub = new FakeGitHub();
        gitHub.CommitPages[0] = FakeGitHub.Page(
            FakeGitHub.Commit("feat(f172.7): read live\\n\\nThe body says more.", "2026-11-29T23:30:00-02:00"));

        var commits = await Reader(gitHub).ReadCommitsAsync(Recent.Start, CancellationToken.None);

        Assert.That(commits, Is.EqualTo(new[] { new Commit("feat(f172.7): read live", new DateOnly(2026, 11, 30)) }));
    }

    [Test]
    public void ASpentLimit_SaysWhenItResets()
    {
        var resetAt = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
        var gitHub = new FakeGitHub { Failure = () => FakeGitHub.LimitSpent(resetAt) };

        var spent = Assert.ThrowsAsync<GitHubLimitedException>(() =>
            Reader(gitHub).ReadCommitsAsync(Recent.Start, CancellationToken.None));

        Assert.That(spent.Limit.ResetAt, Is.EqualTo(resetAt));
    }

    [Test]
    public void AForbiddenWithCallsLeft_IsAPlainFailure()
    {
        var gitHub = new FakeGitHub { Failure = () => new HttpResponseMessage(HttpStatusCode.Forbidden) };

        var failed = Assert.ThrowsAsync(Is.TypeOf<HttpRequestException>(), () =>
            Reader(gitHub).ReadCommitsAsync(Recent.Start, CancellationToken.None));

        Assert.That(failed, Is.Not.Null);
    }

    [Test]
    public async Task WithAToken_TheCommitCallsCarryIt()
    {
        var gitHub = new FakeGitHub();
        var options = new NowOptions { GitHubToken = Token };
        var reader = new GitHubRepo(gitHub.Client(), NullLogger<GitHubRepo>.Instance) { Options = options };

        await reader.ReadCommitsAsync(Recent.Start, CancellationToken.None);

        Assert.That(gitHub.Authorizations.Select(call => call.Authorization),
            Is.EqualTo(new[] { $"Bearer {Token}" }));
    }

    [Test]
    public async Task WithoutAToken_NoCallCarriesOne()
    {
        var gitHub = new FakeGitHub();

        await Reader(gitHub).ReadCommitsAsync(Recent.Start, CancellationToken.None);

        Assert.That(gitHub.Authorizations.Select(call => call.Authorization), Has.All.Null);
    }

    [Test]
    public void AFailureWithAToken_DoesNotSayTheToken()
    {
        var refused = new FakeGitHub { Failure = () => new HttpResponseMessage(HttpStatusCode.Unauthorized) };
        var reader = new GitHubRepo(refused.Client(), NullLogger<GitHubRepo>.Instance)
        {
            Options = new NowOptions { GitHubToken = Token }
        };

        var failed = Assert.ThrowsAsync<HttpRequestException>(() =>
            reader.ReadCommitsAsync(Recent.Start, CancellationToken.None));

        Assert.That(failed!.ToString(), Does.Not.Contain(Token));
    }

    private static GitHubRepo Reader(FakeGitHub gitHub) =>
        new(gitHub.Client(), NullLogger<GitHubRepo>.Instance);
}
