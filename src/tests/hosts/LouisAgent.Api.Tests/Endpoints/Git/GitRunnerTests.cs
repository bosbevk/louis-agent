using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Endpoints.Git;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;

namespace LouisAgent.Api.Tests.Endpoints.Git;

/// <summary>
/// The git runner keeps to the host's limits: a diff is cut at the host's length and says it was, and a short one is
/// sent whole. Its git starts as the account the engine names for its children.
/// </summary>
public class GitRunnerTests
{
    /// <summary>A diff past the host's length is cut there and says so; one within it is sent whole.</summary>
    [Test]
    public void ADiff_IsCutAtTheHostsLength()
    {
        var git = new GitRunner(new ApiLimits { DiffCharacters = 10 });

        var (cut, truncated) = git.SafeDiff(new string('x', 20));
        var (whole, kept) = git.SafeDiff("+short");

        Assert.That((cut, truncated, whole, kept), Is.EqualTo((new string('x', 10), true, "+short", false)));
    }

    /// <summary>
    /// Git starts as the user the engine's children run as, in its workspace, with no input of the host's to read.
    /// </summary>
    [Test]
    public void Git_StartsAsTheEnginesChildAccount()
    {
        var options = TestPaths.Agent();
        options.Scripts.RunAs = "skill-runner";
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), options, new EngineLimits())
            .WithAudit(InMemoryAuditSink.Shared).Build();
        var git = new GitRunner(new ApiLimits());

        var start = git.StartFor(engine, ["status"]);

        Assert.That((start.UserName, start.WorkingDirectory, start.RedirectStandardInput),
            Is.EqualTo(("skill-runner", engine.WorkspaceRoot, true)));
    }
}
