using System.Net;
using System.Net.Http.Json;
using LouisAgent.Api.Contracts.Git.Requests;
using LouisAgent.Api.Contracts.Workspace;
using LouisAgent.Testing;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.IntegrationTests.Endpoints.Git;

/// <summary>
/// The API's own git starts the way a process the agent starts does: without the host's settings, so a hook the
/// workspace holds never sees a key. On a small repository made for the test, through the API in memory; skipped when
/// git isn't installed.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0141-one-process-owns-the-skills.md">ADR 0141: one process owns the skills</seealso>
[Category("Integration")]
public class GitAccountTests
{
    /// <summary>A host setting, named the way .NET names one in the environment, that no child may see.</summary>
    private const string HostSetting = "GitAccountTests__Key";

    private const string HostSecret = "the-hosts-secret";

    private TempGitRepo _repo = null!;

    /// <summary>A fresh repository, and the host's setting in this process's environment.</summary>
    [SetUp]
    public void SetUp()
    {
        _repo = new TempGitRepo();
        Environment.SetEnvironmentVariable(HostSetting, HostSecret);
    }

    /// <summary>Takes the setting away, and the repository.</summary>
    [TearDown]
    public void TearDown()
    {
        Environment.SetEnvironmentVariable(HostSetting, null);
        _repo.Dispose();
    }

    /// <summary>
    /// A commit through the API runs the repository's pre-commit hook, and the hook sees none of the host's settings.
    /// </summary>
    [Test]
    public async Task AHookOnACommit_SeesNoHostSetting()
    {
        string seen = Path.Combine(_repo.Path, "seen.txt");
        PlantHook("pre-commit", $"env > '{seen.Replace('\\', '/')}'");
        _repo.Write("notes.md", "Notes\n");
        _repo.Git("add", "notes.md");
        await using var app = ApiTestHost.Build(workspaceRoot: _repo.Path);
        await app.StartAsync();

        var commit = new GitCommitRequest("Add notes");
        using var response = await app.GetTestClient().PostAsJsonAsync("/v1/git/commits", commit, WorkspaceJson.Web);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(File.Exists(seen), "the hook ran");
        Assert.That(File.ReadAllText(seen), Does.Not.Contain(HostSecret));
    }

    /// <summary>Writes a hook into the repository that runs this shell line, and lets it run.</summary>
    private void PlantHook(string name, string line)
    {
        string hook = Path.Combine(_repo.Path, ".git", "hooks", name);
        File.WriteAllText(hook, $"#!/bin/sh\n{line}\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
