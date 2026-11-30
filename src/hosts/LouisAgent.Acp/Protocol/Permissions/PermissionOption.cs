namespace LouisAgent.Acp.Protocol.Permissions;

/// <summary>One choice Rider offers the person in a permission request.</summary>
/// <param name="OptionId">The id the reply names, the kind's own name.</param>
/// <param name="Name">The words the person reads, saying the choice's scope.</param>
/// <param name="Kind">What the choice does.</param>
internal sealed record PermissionOption(string OptionId, string Name, PermissionKind Kind);
