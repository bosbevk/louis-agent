using LouisAgent.Composition.Tools;
using LouisAgent.Composition.Messages;
using LouisAgent.Testing;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Api.Contracts.Git.Requests;
using LouisAgent.Api.Contracts.Workspace;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Git.Merges;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.IntegrationTests.Endpoints.Git;

/// <summary>
/// The git routes name resources, commits and branches: a new commit answers 201 with where to read it, and a branch
/// is read and deleted at its own address. On a small repository made for the test, through the API in memory;
/// skipped when git isn't installed.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
[Category("Integration")]
public class GitResourceTests
{
    private string _repo = null!;

    /// <summary>A fresh repository with one commit on main, and no git housekeeping in the background.</summary>
    [SetUp]
    public void SetUp()
    {
        _repo = Path.Combine(Path.GetTempPath(), $"git-api-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_repo);
        try
        {
            Git("init", "-q", "-b", "main");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Outside.Tool(false, "git isn't installed");
        }

        Git("config", "user.email", "test@example.com");
        Git("config", "user.name", "Test");
        Git("config", "commit.gpgsign", "false");
        // No housekeeping in the background, which git starts by itself after a commit and which holds files open.
        Git("config", "maintenance.auto", "false");
        Git("config", "gc.auto", "0");
        File.WriteAllText(Path.Combine(_repo, "readme.md"), "Hallo\n");
        Git("add", "readme.md");
        Git("commit", "-q", "-m", "Begin");
    }

    /// <summary>Deletes the test's repository.</summary>
    [TearDown]
    public void TearDown()
    {
        // git makes its object files read-only; clear that so the folder can go.
        foreach (string file in Directory.EnumerateFiles(_repo, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_repo, recursive: true);
    }

    /// <summary>Runs git in the test's repository and hands back what it printed; a failed run throws with git's words.</summary>
    private string Git(params string[] args)
    {
        var psi = new ProcessStartInfo("git")
        {
            WorkingDirectory = _repo,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (string arg in args) psi.ArgumentList.Add(arg);
        using var process = Process.Start(psi)!;
        var error = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"git {string.Join(' ', args)} failed: {error.Result}");
        return output;
    }

    /// <summary>A commit answers 201, and its Location reads the commit just made.</summary>
    [Test]
    public async Task ACommit_Answers201_WithItsLocation()
    {
        await using var app = ApiTestHost.Build(workspaceRoot: _repo);
        await app.StartAsync();
        var client = app.GetTestClient();
        File.WriteAllText(Path.Combine(_repo, "notes.md"), "Notes\n");
        Git("add", "notes.md");

        var commit = new GitCommitRequest("Add notes");
        using var response = await client.PostAsJsonAsync("/v1/git/commits", commit, WorkspaceJson.Web);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(response.Headers.Location?.OriginalString,
            Is.EqualTo($"/v1/git/commits/{Git("rev-parse", "HEAD").Trim()}"));
        using var read = await client.GetAsync(response.Headers.Location);
        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>A branch whose name holds a slash is read, then deleted, at its own address.</summary>
    [Test]
    public async Task ABranchWithASlash_IsReadThenDeleted()
    {
        await using var app = ApiTestHost.Build(workspaceRoot: _repo);
        await app.StartAsync();
        var client = app.GetTestClient();
        // Made on HEAD, so it is already merged and may be deleted.
        Git("branch", "feature/x");

        using var read = await client.GetAsync("/v1/git/branches/feature/x");
        using var body = JsonDocument.Parse(await read.Content.ReadAsStringAsync());
        using var delete = await client.DeleteAsync("/v1/git/branches/feature/x");

        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body.RootElement.GetProperty("branch").GetProperty("name").GetString(), Is.EqualTo("feature/x"));
        Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(Git("branch", "--list", "feature/x").Trim(), Is.Empty);
    }

    /// <summary>Merging the checked-out branch into itself is refused, in the git tabs' own words.</summary>
    [Test]
    public async Task MergingTheCheckedOutBranch_IsRefused_InTheGitTabsWords()
    {
        await using var app = ApiTestHost.Build(workspaceRoot: _repo);
        await app.StartAsync();
        var client = app.GetTestClient();

        var merge = new GitBranchRequest("main");
        using var response = await client.PostAsJsonAsync("/v1/git/merge", merge, WorkspaceJson.Web);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        var checkedOut = new MergeCheckedOutBranchHoles("main");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(body.RootElement.GetProperty("error").GetProperty("message").GetString(),
            Is.EqualTo(MessageText.Format(ApiGitText.MergeCheckedOutBranch, checkedOut)));
    }
}
