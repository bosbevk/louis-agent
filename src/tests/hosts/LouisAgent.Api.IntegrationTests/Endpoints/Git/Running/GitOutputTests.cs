using System.Net.Http.Json;
using LouisAgent.Api.Contracts.Git.Replies;
using LouisAgent.Api.Contracts.Workspace;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.IntegrationTests.Endpoints.Git.Running;

/// <summary>A diff reaches the web app exactly as git wrote it: its line ends, and every letter of it.</summary>
[Category("Integration")]
public class GitOutputTests
{
    /// <summary>A line whose accented letters take two bytes each, so some fall where one read ends.</summary>
    private const string Afrikaans = "Môre sê die reënboë vir Danié: “Dít was ’n goeie lêer, nè?”";

    /// <summary>Enough lines to fill many reads, in a diff still shorter than the one the API sends.</summary>
    private const int Lines = 5000;

    private TempGitRepo _repo = null!;

    /// <summary>A fresh repository that keeps a file's line ends as they are.</summary>
    [SetUp]
    public void SetUp()
    {
        _repo = new TempGitRepo();
        _repo.Git("config", "core.autocrlf", "false");
    }

    /// <summary>Takes the repository away.</summary>
    [TearDown]
    public void TearDown() => _repo.Dispose();

    /// <summary>A file with Windows line ends keeps them in its diff, and git's own lines keep theirs.</summary>
    [Test]
    public async Task ADiff_KeepsTheFilesLineEnds()
    {
        _repo.Write("notes.txt", "one\r\ntwo\r\n");
        _repo.Git("add", "notes.txt");
        _repo.Git("commit", "-q", "-m", "Add notes");
        _repo.Write("notes.txt", "one\r\nthree\r\n");

        string diff = await DiffAsync("notes.txt");

        Assert.That(diff, Does.EndWith("+++ b/notes.txt\n@@ -1,2 +1,2 @@\n one\r\n-two\r\n+three\r\n"));
    }

    /// <summary>A long file with Afrikaans letters comes back whole, with none of them broken.</summary>
    [Test]
    public async Task ADiff_KeepsEveryLetter()
    {
        _repo.Write("storie.txt", string.Concat(Enumerable.Repeat($"{Afrikaans}\n", Lines)));

        string diff = await DiffAsync("storie.txt");

        Assert.That(diff, Does.EndWith(string.Concat(Enumerable.Repeat($"+{Afrikaans}\n", Lines))));
    }

    /// <summary>What the API sends as a file's diff.</summary>
    private async Task<string> DiffAsync(string path)
    {
        await using var app = ApiTestHost.Build(workspaceRoot: _repo.Path);
        await app.StartAsync();
        var reply = await app.GetTestClient()
            .GetFromJsonAsync<DiffReply>($"/v1/git/diff?path={path}", WorkspaceJson.Web);
        Assert.That(reply!.Truncated, Is.False, "the diff was cut, so its end isn't git's");
        return reply.Diff;
    }
}
