using System.Text.RegularExpressions;

namespace LouisAgent.Core.Tests.Hosting.Audit;

/// <summary>
/// The gate on the audit coverage: every folder under <c>src/hosts</c> is named in one of two lists, a host that runs
/// tools has a test file deriving the audit contract, and the hosts whose callers can answer have one deriving the
/// asking contract. A host with none is a host nobody has proved writes who called.
/// </summary>
/// <remarks>
/// Reads source text only, since core's tests reference no host's tests, and never reaches <c>demos/</c>: the
/// orchestrator is held by its own tests (ADR 0074).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0074-the-folders-say-what-ships.md">ADR 0074: the folders say what ships</seealso>
public partial class EveryHostIsCoveredTests
{
    /// <summary>The hosts that run tools, each proved by a fixture in its own tests.</summary>
    private static readonly string[] WithAFixture = ["Cli", "Acp", "Api", "Api.Evals", "Mcp"];

    /// <summary>The hosts whose callers can answer a request for approval, so each proves an ask too.</summary>
    private static readonly string[] WithAnAskingFixture = ["Cli", "Acp", "Api"];

    /// <summary>The hosts that run no tools, each with why nothing is proved there.</summary>
    private static readonly Dictionary<string, string> WithoutTools = new()
    {
        ["Accounts"] = "keeps people's accounts; no agent runs in it",
        ["Accounts.Contracts"] = "the accounts' records and routes; no code that runs",
        ["Accounts.Hosting"] = "wires the accounts into a site's host; it runs no tool",
        ["Api.Budgets"] = "checks a site's spending before a request; it runs no tool",
        ["Api.Contracts"] = "the API's records and routes; no code that runs",
    };

    /// <summary>Every folder under src/hosts is named in one of the lists, and none in both.</summary>
    [Test]
    public void TheTwoLists_NameEveryHost_AndNoOther() =>
        Assert.That(
            Gaps(TestPaths.RepoRoot).Where(gap => gap.Contains("is in neither list") || gap.Contains("is in both lists")),
            Is.Empty);

    /// <summary>Every host that runs tools has a test file deriving the audit contract.</summary>
    [Test]
    public void EveryHostThatRunsTools_HasAFixtureDerivingTheContract() =>
        Assert.That(Gaps(TestPaths.RepoRoot).Where(gap => gap.Contains("no fixture")), Is.Empty);

    /// <summary>The CLI, the ACP server and the API each have a fixture that proves an ask and its answer.</summary>
    [Test]
    public void TheCliTheAcpServerAndTheApi_EachHaveAFixtureThatAsks() =>
        Assert.That(Gaps(TestPaths.RepoRoot).Where(gap => gap.Contains("no asking fixture")), Is.Empty);

    /// <summary>A host folder in neither list is named, so a new host can't slip past the gate.</summary>
    [Test]
    public void AHostInNeitherList_IsNamed()
    {
        using var repo = new FakeRepo("Cli", "Brand.New");

        Assert.That(Gaps(repo.Root), Does.Contain("LouisAgent.Brand.New is in neither list"));
    }

    /// <summary>A list that names a host with no folder is named too, so the lists can't drift from the tree.</summary>
    [Test]
    public void AListedHostWithNoFolder_IsNamed()
    {
        using var repo = new FakeRepo("Cli");

        Assert.That(Gaps(repo.Root), Does.Contain("LouisAgent.Acp is listed but has no folder under src/hosts"));
    }

    /// <summary>A host that runs tools and has no test deriving either contract is named.</summary>
    [Test]
    public void AHostWithNoFixture_IsNamed()
    {
        using var repo = new FakeRepo("Mcp");
        repo.AddTestFile("Mcp", "public class SomethingElse { }");

        Assert.That(Gaps(repo.Root), Does.Contain("LouisAgent.Mcp has no fixture deriving HostAuditContract"));
    }

    /// <summary>A fixture deriving the base contract proves a host that has no one to answer.</summary>
    [TestCase("HostAuditContract")]
    [TestCase("AskingHostAuditContract")]
    public void AHostWithAFixture_IsNotNamed(string contract)
    {
        using var repo = new FakeRepo("Mcp");
        repo.AddTestFile("Mcp", $"public class McpTests(int route)\n    : {contract} {{ }}");

        Assert.That(Gaps(repo.Root), Has.None.Contains("LouisAgent.Mcp has no fixture"));
    }

    /// <summary>A host whose caller can answer, with only the base contract, is named.</summary>
    [Test]
    public void AHostThatCanAnswer_WithNoAskingFixture_IsNamed()
    {
        using var repo = new FakeRepo("Acp");
        repo.AddTestFile("Acp", "public class AcpTests : HostAuditContract { }");

        Assert.That(Gaps(repo.Root),
            Does.Contain("LouisAgent.Acp has no asking fixture deriving AskingHostAuditContract"));
    }

    /// <summary>A comment that merely mentions the contract is no fixture.</summary>
    [Test]
    public void AMention_InAComment_IsNoFixture()
    {
        using var repo = new FakeRepo("Mcp");
        repo.AddTestFile("Mcp", "// the fixture : HostAuditContract goes here\npublic class SomethingElse { }");

        Assert.That(Gaps(repo.Root), Does.Contain("LouisAgent.Mcp has no fixture deriving HostAuditContract"));
    }

    /// <summary>An abstract class deriving the contract is no fixture, since nothing runs it.</summary>
    [Test]
    public void AnAbstractClass_DerivingTheContract_IsNoFixture()
    {
        using var repo = new FakeRepo("Mcp");
        repo.AddTestFile("Mcp", "public abstract class McpBase : HostAuditContract { }");

        Assert.That(Gaps(repo.Root), Does.Contain("LouisAgent.Mcp has no fixture deriving HostAuditContract"));
    }

    /// <summary>A host in both lists is named, so the lists can't both claim it.</summary>
    [Test]
    public void AHostInBothLists_IsNamed()
    {
        using var repo = new FakeRepo("Mcp", "Accounts");

        Assert.That(Gaps(repo.Root, ["Mcp", "Accounts"]), Does.Contain("LouisAgent.Accounts is in both lists"));
    }

    /// <summary>What is missing under this repository's root, one line a gap.</summary>
    private static List<string> Gaps(string repoRoot, string[]? withAFixture = null)
    {
        var gaps = new List<string>();
        string[] fixtureHosts = withAFixture ?? WithAFixture;
        string hosts = Path.Combine(repoRoot, "src", "hosts");
        var folders = Directory.EnumerateDirectories(hosts).Select(folder => Path.GetFileName(folder)!).ToHashSet();
        var named = fixtureHosts.Concat(WithoutTools.Keys).Select(name => $"LouisAgent.{name}").ToHashSet();

        gaps.AddRange(folders.Except(named).Order().Select(folder => $"{folder} is in neither list"));
        gaps.AddRange(fixtureHosts.Intersect(WithoutTools.Keys).Order().Select(host => $"LouisAgent.{host} is in both lists"));
        gaps.AddRange(named.Except(folders).Order()
            .Select(host => $"{host} is listed but has no folder under src/hosts"));
        gaps.AddRange(fixtureHosts.Where(host => !Derives(repoRoot, host, DerivesAContract()))
            .Select(host => $"LouisAgent.{host} has no fixture deriving HostAuditContract"));
        gaps.AddRange(WithAnAskingFixture.Where(host => !Derives(repoRoot, host, DerivesTheAskingContract()))
            .Select(host => $"LouisAgent.{host} has no asking fixture deriving AskingHostAuditContract"));
        return gaps;
    }

    /// <summary>Whether some source file of the host's test project declares a class the pattern matches.</summary>
    private static bool Derives(string repoRoot, string host, Regex pattern)
    {
        string tests = Path.Combine(repoRoot, "src", "tests", "hosts", $"LouisAgent.{host}.Tests");
        return Directory.Exists(tests) && Directory.EnumerateFiles(tests, "*.cs", SearchOption.AllDirectories)
            .Where(file => !IsBuildOutput(file)).Any(file => pattern.IsMatch(File.ReadAllText(file)));
    }

    /// <summary>Whether the file is under the build's own folders, which hold no source of ours.</summary>
    private static bool IsBuildOutput(string file) =>
        file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(part => part is "bin" or "obj");

    /// <summary>
    /// A concrete class deriving either contract: <c>public class McpTests : HostAuditContract</c> matches, and
    /// <c>public abstract class McpBase : HostAuditContract</c> does not.
    /// </summary>
    [GeneratedRegex(@"(?<!\babstract\s+(?:partial\s+)?)\bclass\s+\w+[^{;]*?:\s*(?:Asking)?HostAuditContract\b")]
    private static partial Regex DerivesAContract();

    /// <summary>
    /// A concrete class deriving the asking contract: <c>public class CliTests : AskingHostAuditContract</c> matches,
    /// and <c>public class CliTests : HostAuditContract</c> does not.
    /// </summary>
    [GeneratedRegex(@"(?<!\babstract\s+(?:partial\s+)?)\bclass\s+\w+[^{;]*?:\s*AskingHostAuditContract\b")]
    private static partial Regex DerivesTheAskingContract();

    /// <summary>A repository's two folders as the gate reads them: its hosts, and its hosts' test projects.</summary>
    private sealed class FakeRepo : IDisposable
    {
        /// <summary>Makes the repository with a folder for each host named.</summary>
        public FakeRepo(params string[] hosts)
        {
            Root = Directory.CreateTempSubdirectory("every-host-").FullName;
            foreach (string host in hosts)
            {
                Directory.CreateDirectory(Path.Combine(Root, "src", "hosts", $"LouisAgent.{host}"));
                Directory.CreateDirectory(Path.Combine(Root, "src", "tests", "hosts", $"LouisAgent.{host}.Tests"));
            }
        }

        /// <summary>The repository's folder.</summary>
        public string Root { get; }

        /// <summary>Adds a source file to the host's test project.</summary>
        public void AddTestFile(string host, string source) =>
            File.WriteAllText(Path.Combine(Root, "src", "tests", "hosts", $"LouisAgent.{host}.Tests", "Fixture.cs"),
                source);

        /// <summary>Removes the repository.</summary>
        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
