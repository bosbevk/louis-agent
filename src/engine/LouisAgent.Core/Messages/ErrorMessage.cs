
using LouisAgent.Composition.Messages;
using LouisAgent.Core.Messages.Holes;
using System.ComponentModel;

namespace LouisAgent.Core.Messages;
// The message enums (src/docs/CLAUDE.md, *Messages and logging*). Each member is named for what happened, and its
// [Description] is the text, with named holes filled by MessageText.Format (or by the structured logger).

/// <summary>
/// The message system's own texts, and the one text two hosts share (ApiKeyRequired, the API's and the MCP server's).
/// </summary>
public enum ErrorMessage
{
    [Description(
        """
        {Setting} is required: set it in config/.env.secrets,
        or set AGENT_AUTH=off to serve without a key on purpose.
        """)]
    [Holes(typeof(ApiKeyRequiredHoles))]
    ApiKeyRequired,
}
