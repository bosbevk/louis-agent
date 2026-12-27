using LouisAgent.Accounts.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing.Secrets;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Accounts.IntegrationTests.Config;

/// <summary>
/// The sign-in keys' folder is held against the agent's workspace once every link on the way is followed, as the audit
/// record's is. The links are junctions on Windows and symbolic links elsewhere.
/// </summary>
[Category("Integration")]
public class SignInKeysWorkspaceLinkTests
{
    private readonly List<string> _links = [];

    private DirectoryInfo _parent = null!;

    /// <summary>
    /// Makes the folder a test keeps its folders and links in, with the settings file a host won't start without.
    /// </summary>
    [SetUp]
    public void MakeTheParent()
    {
        _parent = Directory.CreateTempSubdirectory("sign-in-keys-link-test-");
        File.WriteAllText(Path.Combine(_parent.FullName, "appsettings.json"), "{}");
    }

    /// <summary>Takes the links away first, so the delete never follows one, then the folder.</summary>
    [TearDown]
    public void RemoveTheParent()
    {
        foreach (string link in _links) FolderLink.Remove(link);
        _links.Clear();
        _parent.Delete(recursive: true);
    }

    /// <summary>A keys' folder whose link leads into the workspace stops the start, saying where it leads.</summary>
    [Test]
    public async Task AKeysFolderThatLeadsIntoTheWorkspace_StopsTheStart()
    {
        string workspace = _parent.CreateSubdirectory("work").FullName;
        string inside = Directory.CreateDirectory(Path.Combine(workspace, "inside")).FullName;
        string keys = Link("keys", inside);

        await AssertTheStartStops(keys, workspace,
            $"{keys}, which leads to {inside}, from Accounts:SignInKeysDirectory");
    }

    /// <summary>A workspace named through a link, whose target holds the keys, stops the start too.</summary>
    [Test]
    public async Task AWorkspaceThatLeadsToTheKeys_StopsTheStart()
    {
        string real = _parent.CreateSubdirectory("real").FullName;
        string workspace = Link("work", real);

        await AssertTheStartStops(Path.Combine(real, "keys"), workspace,
            $"lies inside Agent:WorkspaceRoot {workspace}, which leads to {real}");
    }

    /// <summary>A folder under a link to itself can't be followed, so the start stops, naming it.</summary>
    [Test]
    public async Task AKeysFolderThatCantBeFollowed_StopsTheStart()
    {
        string self = Link("self", Path.Combine(_parent.FullName, "self"));
        string keys = Path.Combine(self, "keys");

        await AssertTheStartStops(keys, _parent.CreateSubdirectory("work").FullName,
            $"{keys} couldn't be followed to where it leads");
    }

    /// <summary>A host with accounts on these two folders doesn't start, and its error says this.</summary>
    private async Task AssertTheStartStops(string keys, string workspace, string said)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = _parent.FullName });
        builder.Configuration.AddInMemoryCollection([
            KeyValuePair.Create<string, string?>("Accounts:SqlUrl", "Server=tcp:127.0.0.1,1;Connect Timeout=1"),
            KeyValuePair.Create<string, string?>("Accounts:SignInKeysDirectory", keys),
            KeyValuePair.Create<string, string?>("Products:test:Hosts:0", "localhost")
        ]);
        builder.AddLouisAgent(parts =>
        {
            parts.Accounts();
            parts.Services.AddSingleton(new AgentOptions { WorkspaceRoot = workspace });
        });
        await using var app = builder.Build();

        Assert.That(() => app.UseLouisAgent(), Throws.InvalidOperationException.With.Message.Contains(said));
    }

    /// <summary>Makes a link in the test's folder to the target, kept to be taken away first.</summary>
    private string Link(string name, string target)
    {
        string link = Path.Combine(_parent.FullName, name);
        FolderLink.Make(link, target);
        _links.Add(link);
        return link;
    }
}
