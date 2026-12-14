using LouisAgent.Abstractions.Sessions;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Cli.Tests;

/// <summary>
/// The CLI's record, through its console: the interactive chat and a single prompt each name the person at this
/// machine, by the operating-system account the host runs as, on every line, the answers typed at the console too.
/// </summary>
/// <param name="run">Whether the person chats, or runs a single prompt as a script does.</param>
[TestFixture(ConsoleRun.Chat)]
[TestFixture(ConsoleRun.SinglePrompt)]
public class CliAuditCoverageTests(CliAuditCoverageTests.ConsoleRun run) : AskingHostAuditContract
{
    /// <summary>How the CLI was started: a chat, or one prompt and exit.</summary>
    public enum ConsoleRun
    {
        /// <summary>The interactive chat, ended by the person.</summary>
        Chat,

        /// <summary>One prompt given on the command line, answered, and done.</summary>
        SinglePrompt,
    }

    /// <summary>What the person types to the model, which follows its script whatever it reads.</summary>
    private const string Prompt = "See to the desk.";

    /// <summary>This fixture's own record.</summary>
    private readonly InMemoryAuditSink _sink = new();

    /// <inheritdoc />
    protected override IReadOnlyList<AuditEvent> Lines => [.. _sink.Records, .. _sink.Decisions];

    /// <inheritdoc />
    protected override AuditPrincipal ExpectedPrincipal { get; } =
        new(PrincipalKind.PersonAtThisMachine, Environment.UserName);

    /// <inheritdoc />
    protected override AuditAuthority ExpectedAuthority { get; } =
        AuditAuthority.OfPolicy(nameof(AskBeforeDestructive));

    /// <inheritdoc />
    protected override Task CallAReadAsync() => RunCallingAsync(nameof(HostAuditTools.LookAtTheDesk), answer: null);

    /// <inheritdoc />
    protected override Task CallAQuietEffectAsync() =>
        RunCallingAsync(nameof(HostAuditTools.TidyTheDesk), answer: null);

    /// <inheritdoc />
    protected override Task CallAnAskedEffectAsync(bool approve) =>
        RunCallingAsync(nameof(HostAuditTools.ClearTheDesk), approve ? ConsoleAnswer.Yes : ConsoleAnswer.No);

    /// <summary>
    /// Runs the CLI on the console, its model calling this tool and then done, and the person typing the answer when
    /// the call is put to them.
    /// </summary>
    private Task RunCallingAsync(string tool, ConsoleAnswer? answer)
    {
        string typed = answer is { } given ? $"{given.Wire()}\n" : "";
        var output = new StringWriter();
        return run switch
        {
            ConsoleRun.Chat => new ConsoleChat(EngineCalling(tool), new StringReader($"{Prompt}\n{typed}exit\n"),
                output).RunAsync(),
            _ => new ConsoleChat(EngineCalling(tool), new StringReader(typed), output).RunSinglePromptAsync(Prompt),
        };
    }

    /// <summary>
    /// An engine as the CLI's host builds one with no policy named, auditing to this fixture's sink, its model
    /// calling this tool and then saying it is done.
    /// </summary>
    private AgentEngine EngineCalling(string tool)
    {
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("c1", tool)])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "Done.")));
        return AgentEngine.CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([new HostAuditTools()]).WithApprovals(AskBeforeDestructive.Instance).WithAudit(_sink)
            .Build();
    }
}
