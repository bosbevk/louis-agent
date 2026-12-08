namespace LouisAgent.Abstractions.Tools.Audit;

/// <summary>
/// Marks a tool's argument whose value the audit record may keep readable, cut to the host's limit; every argument
/// not marked is kept only as a keyed hash.
/// </summary>
/// <remarks>
/// A readable value is what the model sent, before the tool checked it: it may be refused, and it may hold a
/// person's details. So mark only a plain value a reader needs to see, such as a branch's name, never a free text,
/// a path a person chose or anything named for a secret, which the host refuses at start. On a positional record,
/// mark the property, as <c>[property: ReadableInAudit]</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property, Inherited = false)]
public sealed class ReadableInAuditAttribute : Attribute;
