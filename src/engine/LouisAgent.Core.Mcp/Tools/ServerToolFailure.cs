using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Acceptance;
using LouisAgent.Core.Mcp.Connecting.Checks;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Calls;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;
using LouisAgent.Core.Mcp.Messages.Holes.Links.Reader;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tools;

/// <summary>
/// Which of its endings a call or a read that failed came to, as the failure the model is told: the tool said that it
/// failed, it was never run, what it read is gone, or nobody knows. Only what is sure is told as not run, since the
/// model and the audit rely on it.
/// </summary>
internal static class ServerToolFailure
{
    /// <summary>What a call that gave no result came to.</summary>
    public static Exception Of(Exception failure, string tool) => failure switch
    {
        ToolsNotAcceptedException => NoLongerAccepted(failure, tool),
        _ when IsSurelyNotDone(failure) => NotRun(failure, tool),
        _ => MayHaveRun(failure, tool),
    };

    /// <summary>
    /// What a read that gave no result came to: what its link pointed to is gone, it was never sent, it ended in one of
    /// the connection's own endings, told in our words, or nobody knows how.
    /// </summary>
    public static Exception OfRead(Exception failure, string tool, string server) => failure switch
    {
        ResourceNotFoundException => NoLongerThere(failure, tool, server),
        ToolsNotAcceptedException => NoLongerAccepted(failure, tool),
        _ when IsSurelyNotDone(failure) => NotRun(failure, tool),
        TimeoutException or InvalidDataException or NotSupportedException => ReadFailed(failure, tool),
        IOException when failure.GetType() == typeof(IOException) => ReadFailed(failure, tool),
        _ => ReadFailedOtherwise(failure, tool),
    };

    /// <summary>
    /// What of a failed read may be logged: the connection's own endings in their own words, and any other failure by
    /// its type alone, since its text and its inner ones are the server's or the SDK's and may hold the link's address.
    /// </summary>
    public static string OfReadForLog(Exception failure) => failure switch
    {
        ResourceNotFoundException or ToolsNotAcceptedException => failure.Message,
        _ when IsSurelyNotDone(failure) => failure.Message,
        TimeoutException or InvalidDataException or NotSupportedException => failure.Message,
        IOException when failure.GetType() == typeof(IOException) => failure.Message,
        _ => failure.GetType().Name,
    };

    /// <summary>
    /// Whether the connection's own ending says the server surely did nothing: it was never reached, its certificate
    /// wasn't approved, no token could go, or it refused the one that went.
    /// </summary>
    private static bool IsSurelyNotDone(Exception failure) =>
        failure is ServerNotReachedException or CertificateNotApprovedException or TokenNotGivenException
            or TokenRefusedException;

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

    /// <summary>
    /// The server no longer has what the link pointed to, so nothing was read, which the audit knows.
    /// </summary>
    private static EffectNotAppliedException NoLongerThere(Exception failure, string tool, string server)
    {
        var gone = new LinkNoLongerThereHoles(tool, server);
        return new EffectNotAppliedException(MessageText.Format(McpServersToolMessage.LinkNoLongerThere, gone),
            failure);
    }

    /// <summary>
    /// A read that ended in one of the connection's own endings, told in its words, which hold no address and nothing
    /// of the server's.
    /// </summary>
    private static ServerToolException ReadFailed(Exception failure, string tool)
    {
        var failed = new LinkReadFailedHoles(tool, failure.Message);
        return new ServerToolException(MessageText.Format(McpServersToolMessage.LinkReadFailed, failed), failure);
    }

    /// <summary>
    /// A read that ended some way nobody can name: told with none of the failure's own words, which are the server's
    /// or the SDK's, and with nothing to check, since a read changes nothing.
    /// </summary>
    private static ServerToolException ReadFailedOtherwise(Exception failure, string tool)
    {
        var failed = new LinkReadFailedOtherwiseHoles(tool);
        return new ServerToolException(MessageText.Format(McpServersToolMessage.LinkReadFailedOtherwise, failed),
            failure);
    }

    /// <summary>The tool may have done all of its work, some of it or none.</summary>
    private static ServerToolException MayHaveRun(Exception failure, string tool)
    {
        var mayHaveRun = new ToolMayHaveRunHoles(tool);
        return new ServerToolException(MessageText.Format(McpServersToolMessage.ToolMayHaveRun, mayHaveRun), failure);
    }
}
