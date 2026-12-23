using LouisAgent.Choices;
using LouisAgent.Core.Agent.Commands;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Remote;
using LouisAgent.Core.Tests.Prompting.Headers.Agent.Running;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Commands;

/// <summary>
/// What the user types that the model never sees: /help, /tools, /skills, /approve, /reject and /usage are answered
/// here; anything else is a prompt. What /tools lists is ToolListTests', the drafts approved and rejected are
/// SkillCommandsTests' and SkillDecisionsTests', and a command typed wrong is MistypedCommandTests'.
/// </summary>
public class UserCommandsTests
{
    /// <summary>The commands over a skills folder that isn't there.</summary>
    private static UserCommands Commands()
    {
        var library = SkillLibrary.Read(Path.Combine(Path.GetTempPath(), "no-skills-here"), AnsweringRunner.Of("2"));
        return new UserCommands(() => library, new SkillDecisions(() => library), () => null, OneTool);
    }

    /// <summary>A chat with one tool, under no rule.</summary>
    private static ToolList OneTool =>
        new([AIFunctionFactory.Create(() => "", "Look", "")], approvals: null, toolsetNotes: null);

    /// <summary>The commands on a host whose skills' owner refuses every connection.</summary>
    private static UserCommands CommandsWithNoOwner()
    {
        var owner = new StubHandler(_ => throw new HttpRequestException("Connection refused"));
        string copies = Path.Combine(Path.GetTempPath(), "no-copies-here");
        var http = new HttpClient(owner) { BaseAddress = new Uri("http://owner.test/") };
        var library = new RemoteSkillLibrary(http, copies);
        return new UserCommands(() => library, new SkillDecisions(() => library), () => null, OneTool);
    }

    /// <summary>What /help says on a host that adds nothing of its own.</summary>
    private const string Help = """
                                - /help: lists what you can type
                                - /tools: lists the agent's tools, and which of them wait for your yes
                                - /skills: lists the skills the agent made; /skills <Name> shows a waiting one
                                - /approve <Name> <Hash>: gives a waiting skill to every chat
                                - /reject <Name>: deletes a waiting skill
                                - /usage: shows this session's tokens and cost
                                """;

    /// <summary>The name each command is typed by.</summary>
    private static IReadOnlyList<string> CommandNames => SettingChoice.Names<UserCommand>();

    /// <summary>
    /// Anything that isn't a command is a prompt, and gets no reply here: a command's word without its slash too.
    /// </summary>
    [TestCase("hello")]
    [TestCase("")]
    [TestCase("/unknown thing")]
    [TestCase("tell me about /usage")]
    [TestCase("usage")]
    [TestCase("help me with this")]
    [TestCase("Approve it")]
    public async Task APrompt_IsNotACommand(string input) =>
        Assert.That(await Commands().HandleAsync(input, sessionUsage: null), Is.Null);

    /// <summary>/help lists every command, a line each, however it is typed.</summary>
    [TestCase("/help")]
    [TestCase("  /HELP  ")]
    public async Task Help_ListsEveryCommand(string input) =>
        Assert.That(await Commands().HandleAsync(input, sessionUsage: null), Is.EqualTo(Help));

    /// <summary>What the host adds to /help comes after the commands.</summary>
    [Test]
    public async Task Help_EndsWithTheHostsOwnLines() =>
        Assert.That(await Commands().HandleAsync("/help", sessionUsage: null, hostHelp: "- exit: ends the chat"),
            Is.EqualTo($"{Help}\n- exit: ends the chat"));

    /// <summary>/help needs no skill, so it answers also when the skills' owner can't be reached.</summary>
    [Test]
    public async Task Help_WhenTheSkillsCantBeReached_StillAnswers() =>
        Assert.That(await CommandsWithNoOwner().HandleAsync("/help", sessionUsage: null), Is.EqualTo(Help));

    /// <summary>Every command there is gets an answer, and one line in /help that opens with its name.</summary>
    [TestCaseSource(nameof(CommandNames))]
    public async Task EveryCommand_IsAnswered_AndHasItsLine(string name)
    {
        string? answer = await Commands().HandleAsync(name, sessionUsage: null);
        string? help = await Commands().HandleAsync("/help", sessionUsage: null);

        string[] lines = help?.Split('\n') ?? [];
        Assert.Multiple(() =>
        {
            Assert.That(answer, Is.Not.Null.And.Not.Empty);
            Assert.That(lines.Count(line => line.Split(' ', ':') is ["-", var typed, ..] && typed == name),
                Is.EqualTo(1), $"/help has one line for {name}");
        });
    }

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

    /// <summary>
    /// /tools lists the chat's tools, however it is typed, also when the skills' owner can't be reached.
    /// </summary>
    [Test]
    public async Task Tools_ListsTheChatsTools() =>
        Assert.That(await CommandsWithNoOwner().HandleAsync("  /TOOLS  ", sessionUsage: null),
            Is.EqualTo("Runs without asking you:\n- Look"));

    /// <summary>/approve or /reject of a name no draft has says so, and where the drafts are listed.</summary>
    [TestCase("/approve line-count 4c0e81fb")]
    [TestCase("/reject line-count")]
    public async Task ANameWithNoDraft_SaysSo(string input) =>
        Assert.That(await Commands().HandleAsync(input, sessionUsage: null),
            Is.EqualTo("No draft named 'line-count' is waiting; /skills lists the drafts."));

    /// <summary>
    /// A command on a host whose skills' owner can't be reached says so in the reply, rather than failing the chat.
    /// </summary>
    [TestCase("/skills")]
    [TestCase("/skills line-count")]
    [TestCase("/approve line-count 4c0e81fb")]
    [TestCase("/reject line-count")]
    public async Task ACommand_WhenTheSkillsCantBeReached_SaysSo(string input)
    {
        string? reply = await CommandsWithNoOwner().HandleAsync(input, sessionUsage: null);

        Assert.That(reply, Does.Contain("can't be reached").And.Contain("Connection refused"));
    }

    /// <summary>/approve or /reject with no name says how it is typed.</summary>
    [TestCase("/approve", "Usage: /approve <Name> <Hash>, the hash /skills shows.")]
    [TestCase("/reject", "Usage: /reject <Name>")]
    public async Task NoName_SaysHowItIsTyped(string input, string usage) =>
        Assert.That(await Commands().HandleAsync(input, sessionUsage: null), Is.EqualTo(usage));
}
