using System.Net;
using LouisAgent.SiteNow.GitHub;
using LouisAgent.SiteNow.Reading;
using LouisAgent.SiteNow.Reading.Commits;
using LouisAgent.SiteNow.Tests.Reading;

namespace LouisAgent.SiteNow.Tests;

/// <summary>
/// The reader of GitHub takes the three files from main as they are, and the commits of the last three weeks a page
/// at a time, each as its subject and its day. A spent rate limit says when it resets. GitHub is played by a fake.
/// </summary>
public class GitHubRepoTests
{
    /// <summary>The three weeks up to the day the copies were taken, from 10 November.</summary>
    private static readonly RecentDays Recent = RecentDays.For(RepositoryCopies.Taken);

    /// <summary>The three files come back as main holds them.</summary>
    [Test]
    public async Task TheFiles_AreReadFromMain()
    {
        var gitHub = new FakeGitHub();

        var copy = await new GitHubRepo(gitHub.Client()).ReadAsync(Recent, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(copy.Todo, Is.EqualTo(RepositoryCopies.Todo));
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

        var copy = await new GitHubRepo(gitHub.Client()).ReadAsync(Recent, CancellationToken.None);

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
    /// A commit's subject is its message's first line, and its day is the committer's date in UTC, so a commit made
    /// late on the 29th two hours behind UTC falls on the 30th.
    /// </summary>
    [Test]
    public async Task ACommit_IsItsFirstLine_OnItsDayInUtc()
    {
        var gitHub = new FakeGitHub();
        gitHub.CommitPages[0] = FakeGitHub.Page(
            FakeGitHub.Commit("feat(f172.7): read live\\n\\nThe body says more.", "2026-11-29T23:30:00-02:00"));

        var copy = await new GitHubRepo(gitHub.Client()).ReadAsync(Recent, CancellationToken.None);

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
            new GitHubRepo(gitHub.Client()).ReadAsync(Recent, CancellationToken.None));

        Assert.That(spent.Limit.ResetAt, Is.EqualTo(resetAt));
    }

    /// <summary>A refusal that still has calls left is a plain failure, not a spent limit.</summary>
    [Test]
    public void AForbiddenWithCallsLeft_IsAPlainFailure()
    {
        var gitHub = new FakeGitHub { Failure = () => new HttpResponseMessage(HttpStatusCode.Forbidden) };

        var failed = Assert.ThrowsAsync(Is.TypeOf<HttpRequestException>(), () =>
            new GitHubRepo(gitHub.Client()).ReadAsync(Recent, CancellationToken.None));

        Assert.That(failed, Is.Not.Null);
    }
}
