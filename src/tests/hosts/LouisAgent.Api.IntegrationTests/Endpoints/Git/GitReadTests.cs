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
        _repo.Git("config", "filter.a=b.clean", $"echo equals >> '{marker}'; cat");
        _repo.Write(".gitattributes", "* diff=planted filter=planted\nequals.txt filter=a=b\n");

        // A file whose driver's name holds an equals sign, committed, then changed to text of the same length, so a
        // read has to pass it through its filter to compare.
        _repo.Write("equals.txt", "one\n");
        _repo.Git("add", ".gitattributes", "equals.txt");
        _repo.Git("commit", "-q", "-m", "Equals");
        _repo.Write("equals.txt", "two\n");
        _repo.Write("readme.md", "Hallo, changed\n");
        File.Delete(_marker);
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
            "/v1/git/status", "/v1/git/diff?path=readme.md", "/v1/git/diff?path=equals.txt", "/v1/git/commits",
            $"/v1/git/commits/{head}",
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

    /// <summary>
    /// A submodule keeps its own configuration, which the repository's list of driver programs never sees, and the
    /// repository's can ask for a submodule's diff in full: no read runs the submodule's programs, and the moved
    /// submodule still shows.
    /// </summary>
    [Test]
    public async Task ASubmodulesOwnPrograms_RunOnNoRead()
    {
        using var source = new TempGitRepo();
        _repo.Git("-c", "protocol.file.allow=always", "submodule", "add", "-q", source.Path.Replace('\\', '/'), "sub");
        _repo.Git("commit", "-q", "-m", "Sub");

        // The submodule's own drivers, a commit that moves it, and a change to read through its filter.
        string marker = _marker.Replace('\\', '/');
        _repo.Git("-C", "sub", "config", "user.email", "test@example.com");
        _repo.Git("-C", "sub", "config", "user.name", "Test");
        _repo.Git("-C", "sub", "config", "filter.inner.clean", $"echo inner-clean >> '{marker}'; cat");
        _repo.Git("-C", "sub", "config", "diff.inner.textconv", $"echo inner-textconv >> '{marker}' #");
        _repo.Write("sub/.gitattributes", "* filter=inner diff=inner\n");
        _repo.Git("-C", "sub", "add", ".");
        _repo.Git("-C", "sub", "commit", "-q", "-m", "Moved");
        _repo.Write("sub/readme.md", "Hallx\n");
        _repo.Git("config", "diff.submodule", "diff");
        File.Delete(_marker);

        string head = _repo.Git("rev-parse", "HEAD").Trim();
        await using var app = ApiTestHost.Build(workspaceRoot: _repo.Path);
        await app.StartAsync();
        var client = app.GetTestClient();
        string status = await client.GetStringAsync("/v1/git/status");
        var answers = new List<HttpStatusCode>();
        foreach (string read in new[] { "/v1/git/diff?path=sub", "/v1/git/commits", $"/v1/git/commits/{head}" })
        {
            using var response = await client.GetAsync(read);
            answers.Add(response.StatusCode);
        }

        Assert.Multiple(() =>
        {
            Assert.That(answers, Is.All.EqualTo(HttpStatusCode.OK));
            Assert.That(File.Exists(_marker) ? File.ReadAllText(_marker) : "", Is.Empty, "a planted program ran");
            Assert.That(status, Does.Contain("\"sub\""), "the moved submodule didn't show");
        });
    }
}
