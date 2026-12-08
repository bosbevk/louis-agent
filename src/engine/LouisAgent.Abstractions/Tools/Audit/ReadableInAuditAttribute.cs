namespace LouisAgent.Abstractions.Tools.Audit;

/// <summary>
/// Marks a tool's argument whose value the audit record may keep readable, cut to the host's limit; every argument
/// not marked is kept only as a keyed hash.
/// </summary>
/// <remarks>
/// A readable value is what the model sent, before the tool checked it: it may be refused, and it may hold a
/// person's details. So mark only a value that names the operation's target in the agent's own world, such as a
/// workspace-relative path or a branch; never a free text, a person's words or details, a file's contents, a commit
/// message or a URL. The host refuses at start a mark on anything but a string, a flag or a choice, and on a field
/// named for a secret. On a positional record, mark the property, as <c>[property: ReadableInAudit]</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property, Inherited = false)]
public sealed class ReadableInAuditAttribute : Attribute;
