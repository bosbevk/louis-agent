using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Logging.Content;
using LouisAgent.Core.Logging.Messages;
using LouisAgent.Core.Logging.Messages.Holes;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Logging;

/// <summary>
/// Records of tool calls the guards had to step in on, one JSON line each under the log directory, never on the
/// console. The tool, the sizes and the outcome stay in clear; what the tool was given shows as the
/// <c>Agent:LogContent</c> setting says.
/// </summary>
public static class ToolCallRecords
{
    /// <summary>How much of the user's request a record keeps when the values are shown in full.</summary>
    private const int RequestShown = 500;

    private static readonly ILogger Records = AgentLogging.LoggerFactory.CreateLogger("Records");

    /// <summary>One record in oversized-tool-results.jsonl, to spot tools that need narrower output.</summary>
    public static void OversizedToolResult(
        string tool, string arguments, int chars, string? userRequest, string outcome, int returnedChars)
    {
        // A missing request stays a JSON null; a present one shows as the log content setting says.
        string? request = userRequest is null ? null : LogContent.Of(userRequest, cut: RequestShown);
        var oversized = new OversizedToolResultHoles(tool, chars, outcome, returnedChars, LogContent.Of(arguments),
            request);
        using (Records.BeginScope(RecordOf("oversized-tool-result")))
            Records.Log(LogLevel.Information, LoggingLogMessage.OversizedToolResult, oversized);
    }

    /// <summary>
    /// One record in truncated-tool-calls.jsonl: calls the model could not finish within the output limit.
    /// </summary>
    public static void TruncatedToolCall(string tool, string arguments, int maxOutputTokens)
    {
        var truncated = new TruncatedToolCallHoles(tool, maxOutputTokens, LogContent.Of(arguments));
        using (Records.BeginScope(RecordOf("truncated-tool-call")))
            Records.Log(LogLevel.Information, LoggingLogMessage.TruncatedToolCall, truncated);
    }

    /// <summary>The scope that sends a line to its record file, by the record's name.</summary>
    private static Dictionary<string, object> RecordOf(string record) =>
        new() { [AgentLogging.RecordProperty] = record };
}
