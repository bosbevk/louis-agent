namespace LouisAgent.Core.Tests.Abstractions.Tools;

/// <summary>
/// Every child an agent starts runs as the account its host names, so no agent's code, a host's, a pack's or a
/// demo's, starts one as the host itself. Only the tests and the developer's own tools may.
/// </summary>
public class HostAccountTests
{
    /// <summary>What starts a child as the host's own user.</summary>
    private const string HostAccount = "ChildAccount.Host";

    /// <summary>The folders whose code may: the tests, and the tools a developer runs by hand.</summary>
    private static readonly string[] Allowed = ["tests", "tools", "bin", "obj"];

    /// <summary>The one file that defines the host's account.</summary>
    private const string Definition = "ChildAccount.cs";

    /// <summary>No agent's code names the host's account when it starts a child.</summary>
    [Test]
    public void NoAgentsCode_StartsAChildAsTheHost()
    {
        var offending = new[] { "src", "packs", "demos" }
            .SelectMany(top => Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, top), "*.cs",
                SearchOption.AllDirectories))
            .Where(file => Path.GetFileName(file) != Definition)
            .Select(file => Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/'))
            .Where(file => !file.Split('/').Any(Allowed.Contains))
            .Where(file => File.ReadAllText(Path.Combine(TestPaths.RepoRoot, file)).Contains(HostAccount))
            .ToList();

        Assert.That(offending, Is.Empty, "a child an agent starts runs as Agent:Scripts:RunAs (ADR 0141)");
    }
}
