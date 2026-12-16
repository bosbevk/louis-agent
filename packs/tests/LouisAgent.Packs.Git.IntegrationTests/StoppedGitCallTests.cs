using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Packs.Git.Running;
using Microsoft.Extensions.AI;

namespace LouisAgent.Packs.Git.IntegrationTests;

/// <summary>
/// A git command finishes though its call was stopped, since git killed half way can leave the repository locked.
/// </summary>
[Category("Integration")]
public class StoppedGitCallTests
{
    private string _repository = null!;

    /// <summary>A repository of the test's own, with one file staged.</summary>
    [SetUp]
    public void SetUp()
    {
        _repository = Directory.CreateTempSubdirectory("stopped-git-").FullName;
        Outside.Tool(Git("init", "-q", "-b", "main").ExitCode == 0, "git isn't installed");
        Git("config", "user.email", "test@example.com");
        Git("config", "user.name", "Test");
        Git("config", "commit.gpgsign", "false");
        // No housekeeping in the background, whose lock file going away would fail the delete.
        Git("config", "maintenance.auto", "false");
        Git("config", "gc.auto", "0");
        File.WriteAllText(Path.Combine(_repository, "readme.md"), "Hello\n");
        Git("add", "--", "readme.md");
    }

    /// <summary>Clears the repository, its read-only object files too.</summary>
    [TearDown]
    public void TearDown()
    {
        foreach (string file in Directory.EnumerateFiles(_repository, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_repository, recursive: true);
    }

    /// <summary>A commit whose call was already stopped is made, and the call answers.</summary>
    [Test]
    public void ACommit_IsMadeThoughItsCallWasStopped()
    {
        var tools = new GitChangeTools(new GitRunner(_repository, ChildAccount.Host));
        AIFunction commit = AgentCatalog.FunctionOf(
            typeof(GitChangeTools).GetMethod(nameof(GitChangeTools.Commit))!, _ => tools);
        var arguments = new AIFunctionArguments { ["message"] = "Made though stopped" };

        Assert.That(async () => await commit.InvokeAsync(arguments, new CancellationToken(canceled: true)),
            Throws.Nothing);
        Assert.That(Git("log", "--format=%s").Output.Trim(), Is.EqualTo("Made though stopped"));
    }

    /// <summary>Git run by the test itself in the repository.</summary>
    private ProcessRunner.Result Git(params string[] args) =>
        ProcessRunner.Run("git", args, _repository, TimeSpan.FromSeconds(30), ChildAccount.Host);
}
