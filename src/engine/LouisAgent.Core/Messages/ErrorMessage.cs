
using LouisAgent.Core.Messages.Holes;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Core.Messages;
// The message enums (src/docs/CLAUDE.md, *Messages and logging*). Each member is named for what happened, and its
// [Description] is the text, with named holes filled by MessageText.Format (or by the structured logger).

/// <summary>
/// The message system's own texts, and the texts two hosts share (the API's and the MCP server's start refusals).
/// </summary>
public enum ErrorMessage
{
    [Description(
        """
        {Setting} is required: set it in the host's user secrets or its key vault,
        or set {AuthSetting} to Off to serve without a key on purpose.
        """)]
    [Holes(typeof(ApiKeyRequiredHoles))]
    ApiKeyRequired,

    [Description(
        """
        {AuthSetting} is Off, so this host names no one who calls it, yet Agent:AuditHashKey is set, so what they send would be hashed under a lasting key:
        leave Agent:AuditHashKey empty for a key made for each run, or give the host its key and set {AuthSetting} to Required.
        """)]
    [Holes(typeof(OpenWithLastingHashKeyHoles))]
    OpenWithLastingHashKey,
}
