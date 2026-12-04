using System.Net;
using LouisAgent.Testing;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.IntegrationTests.Endpoints.Git;

/// <summary>
/// The API's git reads run no program the repository's configuration names: no file monitor, no external diff, no
/// textconv and no filter, whatever a child of the agent planted there. On a small repository made for the test,
/// through the API in memory; skipped when git isn't installed.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0141-one-process-owns-the-skills.md">ADR 0141: one process owns the skills</seealso>
[Category("Integration")]
public class GitReadTests
{
    private TempGitRepo _repo = null!;

    /// <summary>The file a planted program writes when it runs, beside the repository and outside it.</summary>
    private string _marker = null!;

    /// <summary>
    /// A repository whose configuration names a program for each way a read could run one, each writing the marker,
    /// and a change to diff.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _repo = new TempGitRepo();
        _marker = $"{_repo.Path}-ran.txt";
        string marker = _marker.Replace('\\', '/');

        _repo.Git("config", "core.fsmonitor", $"echo fsmonitor >> '{marker}' #");
        _repo.Git("config", "diff.external", $"echo external >> '{marker}' #");
        _repo.Git("config", "diff.planted.textconv", $"echo textconv >> '{marker}' #");
        _repo.Git("config", "filter.planted.clean", $"echo clean >> '{marker}'; cat");
        _repo.Write(".gitattributes", "* diff=planted filter=planted\n");
        _repo.Write("readme.md", "Hallo, changed\n");
    }

    /// <summary>Removes the repository and the marker.</summary>
    [TearDown]
    public void TearDown()
    {
        _repo.Dispose();
        File.Delete(_marker);
    }

    /// <summary>Each read the git tabs make answers, and none of them runs a planted program.</summary>
    [Test]
    public async Task EveryRead_RunsNoProgramTheRepositoryNames()
    {
        string head = _repo.Git("rev-parse", "HEAD").Trim();
        await using var app = ApiTestHost.Build(workspaceRoot: _repo.Path);
        await app.StartAsync();
        var client = app.GetTestClient();
        string[] reads =
        [
            "/v1/git/status", "/v1/git/diff?path=readme.md", "/v1/git/commits", $"/v1/git/commits/{head}",
            "/v1/git/branches", "/v1/git/branches/main"
        ];

        var answers = new List<HttpStatusCode>();
        foreach (string read in reads)
        {
            using var response = await client.GetAsync(read);
            answers.Add(response.StatusCode);
        }

        Assert.Multiple(() =>
        {
            Assert.That(answers, Is.All.EqualTo(HttpStatusCode.OK));
            Assert.That(File.Exists(_marker) ? File.ReadAllText(_marker) : "", Is.Empty, "a planted program ran");
        });
    }
}
