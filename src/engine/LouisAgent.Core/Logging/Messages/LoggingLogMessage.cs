using LouisAgent.Core.Logging.Messages.Holes;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Core.Logging.Messages;
// The message enums (src/docs/CLAUDE.md, *Messages and logging*). Each member is named for what happened, and its
// [Description] is the text, with named holes filled by MessageText.Format (or by the structured logger).

/// <summary>Log lines for the logging itself, written to the console and the run file.</summary>
public enum LoggingLogMessage
{
    [Description(
        "{Tool} returned {Chars} characters, {Outcome} to {ReturnedChars}; arguments {Arguments}; request: {UserRequest}")]
    [Holes(typeof(OversizedToolResultHoles))]
    OversizedToolResult,

    [Description("{Tool} was cut off by the output limit ({MaxOutputTokens} tokens); arguments {Arguments}")]
    [Holes(typeof(TruncatedToolCallHoles))]
    TruncatedToolCall,

    [Description("Logging to {Path}")]
    [Holes(typeof(LoggingToHoles))]
    LoggingTo,

    [Description("File logging disabled; could not use '{Directory}': {Reason}")]
    [Holes(typeof(FileLoggingDisabledHoles))]
    FileLoggingDisabled,
}
