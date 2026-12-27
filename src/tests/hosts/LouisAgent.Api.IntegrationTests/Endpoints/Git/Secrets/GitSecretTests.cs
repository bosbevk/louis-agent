using System.Net;
using System.Net.Http.Json;
using LouisAgent.Api.Contracts.Git.Requests;
using LouisAgent.Api.Contracts.Workspace;
using LouisAgent.Testing;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.IntegrationTests.Endpoints.Git.Secrets;

/// <summary>
/// The git tabs list a secret file and send none of its content, whichever route is asked and however the file is
/// named. On a small repository of made-up values, through the API in memory; skipped when git isn't installed.
/// </summary>
[Category("Integration")]
public class GitSecretTests
{
    /// <summary>What every made-up secret value holds.</summary>
    private const string Value = "made-up";

    private TempGitRepo _repo = null!;

    /// <summary>A repository that tracks two secret files, with a change to each and to the readme.</summary>
    [SetUp]
    public void SetUp()
    {
        _repo = new TempGitRepo();
        Directory.CreateDirectory(Path.Combine(_repo.Path, "config"));
        _repo.Write("config/.env", Settings("first"));
        _repo.Write("credentials.json", Settings("first"));
        _repo.Git("add", ".");
        _repo.Git("commit", "-q", "-m", "Secrets");
        _repo.Write("config/.env", Settings("second"));
        _repo.Write("credentials.json", Settings("second"));
        _repo.Write("readme.md", "Hallo\nWorld\n");
    }

    /// <summary>Removes the repository.</summary>
    [TearDown]
    public void TearDown() => _repo.Dispose();

    /// <summary>A diff asked for by a folder or a pattern lists the secrets it takes in, none of them shown.</summary>
    [TestCase(".", "config/.env", false)]
    [TestCase("config", "config/.env", false)]
    [TestCase("credentials.jso[n]", "credentials.json", false)]
    [TestCase(".", "credentials.json", true)]
    public async Task ADiff_OfWhatHoldsASecret_ShowsNoneOfIt(string path, string listed, bool staged)
    {
        if (staged) _repo.Git("add", ".");

        var (status, answer) = await GetAsync($"/v1/git/diff?path={Uri.EscapeDataString(path)}&staged={staged}");

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(answer, Does.Contain($"diff --git a/{listed}").And.Not.Contain(Value));
        });
    }

    /// <summary>An ordinary file's diff is sent as before.</summary>
    [Test]
    public async Task ADiff_OfAnOrdinaryFile_ShowsIt()
    {
        var (_, answer) = await GetAsync("/v1/git/diff?path=readme.md");

        Assert.That(answer, Does.Contain("World"));
    }

    /// <summary>A commit is read by its hash; any other hash is refused.</summary>
    [Test]
    public async Task ACommit_ReadByAFilesHash_IsRefused()
    {
        string hash = _repo.Git("rev-parse", "HEAD:config/.env").Trim();

        var (status, answer) = await GetAsync($"/v1/git/commits/{hash}");

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.Not.EqualTo(HttpStatusCode.OK));
            Assert.That(answer, Does.Not.Contain(Value));
        });
    }

    /// <summary>A commit and a branch that rename a secret to a plain name list it and show none of it.</summary>
    [Test]
    public async Task ACommitAndABranch_ThatRenameASecret_ShowNoneOfIt()
    {
        _repo.Git("switch", "-q", "-c", "moved");
        _repo.Git("mv", "config/.env", "plain.txt");
        _repo.Git("add", ".");
        _repo.Git("commit", "-q", "-m", "Move");
        string sha = _repo.Git("rev-parse", "HEAD").Trim();
        _repo.Git("switch", "-q", "main");

        var (_, commit) = await GetAsync($"/v1/git/commits/{sha}");
        var (_, branch) = await GetAsync("/v1/git/branches/moved");

        foreach (string answer in new[] { commit, branch })
            Assert.That(answer,
                Does.Contain("diff --git a/config/.env b/plain.txt").And.Contain("World").And.Not.Contain(Value));
    }

    /// <summary>
    /// A setting can name a file git reads for itself. When that file is a secret, a read and a change are refused.
    /// </summary>
    [TestCase("core.attributesFile", "config/.env", "* made-up@\n")]
    [TestCase("include.path", "../config/.env", "[core]\n\tabbrev = made-up\n")]
    public async Task ASettingThatNamesASecret_IsRefused(string key, string file, string line)
    {
        _repo.Write("config/.env", line);
        _repo.Git("config", key, file);

        var (status, read) = await GetAsync("/v1/git/status");
        string change = await CommitAsync("Nothing is staged");

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(read, Does.Contain("names a secret file").And.Not.Contain(Value));
            Assert.That(change, Does.Contain("names a secret file").And.Not.Contain(Value));
        });
    }

    /// <summary>What the API answers when asked to commit with this message.</summary>
    private async Task<string> CommitAsync(string message)
    {
        await using var app = ApiTestHost.Build(workspaceRoot: _repo.Path);
        await app.StartAsync();
        var request = new GitCommitRequest(message);
        using var response = await app.GetTestClient().PostAsJsonAsync("/v1/git/commits", request, WorkspaceJson.Web);
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>A settings file's text: ten lines of made-up values, long enough for git to see a rename.</summary>
    private static string Settings(string which) =>
        string.Concat(Enumerable.Range(1, 10).Select(line => $"KEY{line}={Value}-{(line == 10 ? which : "same")}\n"));

    /// <summary>What the API answers on this route, over the test's repository.</summary>
    private async Task<(HttpStatusCode Status, string Answer)> GetAsync(string route)
    {
        await using var app = ApiTestHost.Build(workspaceRoot: _repo.Path);
        await app.StartAsync();
        using var response = await app.GetTestClient().GetAsync(route);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }
}
