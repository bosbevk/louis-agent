using LouisAgent.Core.Agent.Commands;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Tests.Prompting.Headers.Agent.Running;

namespace LouisAgent.Core.Tests.Agent.Commands;

/// <summary>
/// What the user types that the model never sees: /skills, /approve, /reject and /usage are answered here; anything
/// else is a prompt. The drafts approved and rejected are SkillCommandsTests' and SkillDecisionsTests'.
/// </summary>
public class UserCommandsTests
{
    /// <summary>The commands over a skills folder that isn't there.</summary>
    private static UserCommands Commands()
    {
        var library = SkillLibrary.Read(Path.Combine(Path.GetTempPath(), "no-skills-here"), AnsweringRunner.Of("2"));
        return new UserCommands(() => library, new SkillDecisions(() => library), () => null);
    }

    /// <summary>Anything that isn't a command is a prompt, and gets no reply here.</summary>
    [TestCase("hello")]
    [TestCase("")]
    [TestCase("/unknown thing")]
    [TestCase("tell me about /usage")]
    public async Task APrompt_IsNotACommand(string input) =>
        Assert.That(await Commands().HandleAsync(input, sessionUsage: null), Is.Null);

    /// <summary>/usage without tracking says so.</summary>
    [Test]
    public async Task Usage_WithoutTracking_SaysSo() =>
        Assert.That(await Commands().HandleAsync("/usage", sessionUsage: null),
            Is.EqualTo("Usage isn't tracked in this session."));

    /// <summary>
    /// /skills with nothing made says there are no drafts and no approved skills, not an empty list.
    /// </summary>
    [Test]
    public async Task Skills_WithNone_SaysSo() =>
        Assert.That(await Commands().HandleAsync("/skills", sessionUsage: null),
            Is.EqualTo("No drafts are waiting.\nNo skills are approved yet."));

    /// <summary>/tools is gone with the agent-built tools, so it is a prompt like any other text.</summary>
    [Test]
    public async Task Tools_IsNoLongerACommand() =>
        Assert.That(await Commands().HandleAsync("  /TOOLS  ", sessionUsage: null), Is.Null);

    /// <summary>/approve or /reject of a name no draft has says so, and where the drafts are listed.</summary>
    [TestCase("/approve line-count 4c0e81fb")]
    [TestCase("/reject line-count")]
    public async Task ANameWithNoDraft_SaysSo(string input) =>
        Assert.That(await Commands().HandleAsync(input, sessionUsage: null),
            Is.EqualTo("No draft named 'line-count' is waiting; /skills lists the drafts."));

    /// <summary>/approve or /reject with no name says how it is typed.</summary>
    [TestCase("/approve", "Usage: /approve <Name> <Hash>, the hash /skills shows.")]
    [TestCase("/reject", "Usage: /reject <Name>")]
    public async Task NoName_SaysHowItIsTyped(string input, string usage) =>
        Assert.That(await Commands().HandleAsync(input, sessionUsage: null), Is.EqualTo(usage));
}
