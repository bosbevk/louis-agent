using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Acceptance;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Calls;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tools;

/// <summary>
/// Which of its endings a call that failed came to, as the failure the model is told: the tool said that it failed, it
/// was never run, or nobody knows. Only what is sure is told as not run, since the model and the audit rely on it.
/// </summary>
internal static class ServerToolFailure
{
    /// <summary>What a call that gave no result came to.</summary>
    public static Exception Of(Exception failure, string tool) => failure switch
    {
        ToolsNotAcceptedException => NoLongerAccepted(failure, tool),
        ServerNotReachedException => NotRun(failure, tool),
        _ => MayHaveRun(failure, tool),
    };

    /// <summary>A tool that answered that it failed, told in its own words.</summary>
    public static ServerToolException Of(CallToolResult refusal, string tool, TurnLimits turns)
    {
        var failed = new ToolFailedHoles(tool, ServerToolAnswer.OfRefusal(refusal, tool, turns).Text);
        return new ServerToolException(MessageText.Format(McpServersToolMessage.ToolFailed, failed));
    }

    /// <summary>The call wasn't sent, and making it again is no use until a person has looked.</summary>
    private static EffectNotAppliedException NoLongerAccepted(Exception failure, string tool)
    {
        var noLongerAccepted = new ToolNoLongerAcceptedHoles(tool);
        return new EffectNotAppliedException(
            MessageText.Format(McpServersToolMessage.ToolNoLongerAccepted, noLongerAccepted), failure);
    }

    /// <summary>The tool surely did nothing, which the audit knows by this exception.</summary>
    private static EffectNotAppliedException NotRun(Exception failure, string tool)
    {
        var notRun = new ToolNotRunHoles(tool);
        return new EffectNotAppliedException(MessageText.Format(McpServersToolMessage.ToolNotRun, notRun), failure);
    }

    /// <summary>The tool may have done all of its work, some of it or none.</summary>
    private static ServerToolException MayHaveRun(Exception failure, string tool)
    {
        var mayHaveRun = new ToolMayHaveRunHoles(tool);
        return new ServerToolException(MessageText.Format(McpServersToolMessage.ToolMayHaveRun, mayHaveRun), failure);
    }
}
