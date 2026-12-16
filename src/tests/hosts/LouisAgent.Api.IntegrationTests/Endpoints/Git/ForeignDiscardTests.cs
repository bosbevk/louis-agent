using System.Net;
using LouisAgent.Api.Contracts.Git.Requests;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.IntegrationTests.Endpoints.Git;

/// <summary>
/// With its key off the API throws away no file for another site's web page, and still does for this machine. On a
/// small repository made for the test; skipped when git isn't installed.
/// </summary>
[Category("Integration")]
public class ForeignDiscardTests
{
    /// <summary>The file git doesn't know yet, which a discard deletes.</summary>
    private const string NewFile = "notes.txt";

    private TempGitRepo _repo = null!;

    /// <summary>A repository with one new file in it.</summary>
    [SetUp]
    public void SetUp()
    {
        _repo = new TempGitRepo();
        _repo.Write(NewFile, "mine\n");
    }

    /// <summary>Removes the repository.</summary>
    [TearDown]
    public void TearDown() => _repo.Dispose();

    /// <summary>A site that pointed its own name at this machine is refused, and the file is still there.</summary>
    [Test]
    public async Task AnotherSitesDiscard_IsRefused_AndTheFileIsStillThere()
    {
        var status = await DiscardAsync("evil.example");

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(File.Exists(Path.Combine(_repo.Path, NewFile)), Is.True, "the file is still there");
        });
    }

    /// <summary>The same call to this machine deletes the file, so the refusal is what kept it.</summary>
    [Test]
    public async Task ThisMachinesDiscard_DeletesTheFile()
    {
        var status = await DiscardAsync("localhost");

        Assert.Multiple(() =>
        {
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(File.Exists(Path.Combine(_repo.Path, NewFile)), Is.False, "the file is gone");
        });
    }

    /// <summary>Asks the API, its key off, to discard the new file, under this name.</summary>
    private async Task<HttpStatusCode> DiscardAsync(string host)
    {
        await using var app = ApiTestHost.Build(workspaceRoot: _repo.Path);
        await app.StartAsync();
        var discard = new GitPathsRequest([NewFile]);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/git/discard");
        request.Content = JsonContent.Create(discard);
        request.Headers.Host = host;

        using var response = await app.GetTestClient().SendAsync(request);
        return response.StatusCode;
    }
}
