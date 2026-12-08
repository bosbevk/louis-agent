using LouisAgent.Abstractions.Tools;
using LouisAgent.Packs.DotNet;

namespace LouisAgent.Packs.DotNet.Tests;

/// <summary>
/// The .NET tools' own work around dotnet: a project's path held to the workspace, arguments split as a shell would,
/// and a build's or a test run's output told in short.
/// </summary>
public class DotNetToolsTests
{
    private string _root = null!;

    private DotNetTools _tools = null!;

    /// <summary>A fresh workspace and the tools working in it.</summary>
    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("dotnet-tools-").FullName;
        _tools = new DotNetTools(_root, ChildAccount.Host);
    }

    /// <summary>The workspace goes with the test.</summary>
    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // A build server may still hold a file for a moment; the temp folder is cleared later.
        }
    }

    /// <summary>
    /// A project in a folder named packages is listed, as source may live there; one in build output is not.
    /// </summary>
    [Test]
    public void ListingProjects_ListsAPackagesFolder_AndSkipsBuildOutput()
    {
        foreach (string folder in new[] { "packages/Lib", "bin", "obj", "node_modules" })
            Directory.CreateDirectory(Path.Combine(_root, folder));
        File.WriteAllText(Path.Combine(_root, "packages", "Lib", "Lib.csproj"), "<Project />");
        foreach (string folder in new[] { "bin", "obj", "node_modules" })
            File.WriteAllText(Path.Combine(_root, folder, "Built.csproj"), "<Project />");

        Assert.That(_tools.DotNetListProjects(), Is.EqualTo(Path.Combine("packages", "Lib", "Lib.csproj")));
    }

    /// <summary>Arguments split on spaces, a quoted one kept whole, and blanks give none.</summary>
    [Test]
    public void SplitArguments_HonoursQuotes()
    {
        Assert.That(ProcessRunner.SplitArguments("a \"b c\"  d"), Is.EqualTo(new[] { "a", "b c", "d" }));
        Assert.That(ProcessRunner.SplitArguments("  "), Is.Empty);
    }

    /// <summary>A project above the workspace is refused before dotnet starts.</summary>
    [Test]
    public void TryResolveTarget_RejectsPathsOutsideWorkspace()
    {
        Assert.That(_tools.TryResolveTarget("../outside.csproj", out _, out var error), Is.False);
        Assert.That(error, Does.Contain("inside the workspace"));
    }

    /// <summary>A project's path is the workspace's, relative, as every file tool takes one, even inside it.</summary>
    [Test]
    public void TryResolveTarget_RejectsAnAbsolutePath()
    {
        Assert.That(_tools.TryResolveTarget(_root, out _, out var error), Is.False);
        Assert.That(error, Does.Contain("must be relative"));
    }

    /// <summary>A project that isn't there is refused, saying so, rather than handed to dotnet.</summary>
    [Test]
    public void TryResolveTarget_RejectsMissingPath()
    {
        Assert.That(_tools.TryResolveTarget("missing/App.csproj", out _, out var error), Is.False);
        Assert.That(error, Does.Contain("not found"));
    }

    /// <summary>
    /// A failed build is told by its distinct errors and warnings, each once, without MSBuild's project tag.
    /// </summary>
    [Test]
    public void SummarizeBuild_ExtractsDistinctErrorsAndWarnings()
    {
        const string output = """
                              C:\src\Foo.cs(12,5): error CS1002: ; expected [C:\src\Foo.csproj]
                              C:\src\Foo.cs(12,5): error CS1002: ; expected [C:\src\Foo.csproj]
                              C:\src\Bar.cs(3,1): warning CS0168: The variable 'x' is declared but never used [C:\src\Foo.csproj]
                              """;
        var summary = DotNetTools.SummarizeBuild(new ProcessRunner.Result(1, output, false), includeWarnings: true);

        Assert.That(summary, Does.StartWith("FAILED"));
        Assert.That(summary, Does.Contain("1 error(s), 1 warning(s)"));
        Assert.That(summary, Does.Contain(@"C:\src\Foo.cs(12,5): error CS1002: ; expected"));
        Assert.That(summary, Does.Not.Contain("[C:\\src\\Foo.csproj]"));
    }

    /// <summary>
    /// A test run is told by its totals and each failure with its message and stack, the passes left out.
    /// </summary>
    [Test]
    public void SummarizeTests_ReturnsSummaryAndFailureDetails()
    {
        const string output = """
                                Passed MyTests.Adds [1 ms]
                                Failed MyTests.Divides [3 ms]
                                Error Message:
                                   Expected: 2  But was: 3
                                Stack Trace:
                                   at MyTests.Divides() in C:\src\MyTests.cs:line 20
                                Passed MyTests.Subtracts [1 ms]

                              Failed!  - Failed:     1, Passed:     2, Skipped:     0, Total:     3, Duration: 10 ms - MyTests.dll (net10.0)
                              """;
        var summary = DotNetTools.SummarizeTests(new ProcessRunner.Result(1, output, false));

        Assert.That(summary, Does.Contain("Failed!  - Failed:     1"));
        Assert.That(summary, Does.Contain("Failed MyTests.Divides"));
        Assert.That(summary, Does.Contain("Expected: 2  But was: 3"));
        Assert.That(summary, Does.Contain("MyTests.cs:line 20"));
        Assert.That(summary, Does.Not.Contain("MyTests.Adds"));
    }
}
