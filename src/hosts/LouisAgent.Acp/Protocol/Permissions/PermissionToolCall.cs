namespace LouisAgent.Acp.Protocol.Permissions;

/// <summary>The call a permission request asks about, as Rider's card shows it.</summary>
/// <param name="ToolCallId">The call's id.</param>
/// <param name="Title">The tool and what it is called with, in one line.</param>
/// <param name="Kind">What kind of tool it is, for the card's icon.</param>
/// <param name="RawInput">What it would be called with.</param>
internal sealed record PermissionToolCall(
    string ToolCallId,
    string Title,
    string Kind,
    IDictionary<string, object?>? RawInput);
