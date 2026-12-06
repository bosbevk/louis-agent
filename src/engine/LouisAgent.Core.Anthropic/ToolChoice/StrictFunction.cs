using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Anthropic.ToolChoice;

/// <summary>
/// A tool sent strict: the same tool, with the key the SDK's adapter reads to send it with <c>strict</c>, so the
/// model's call is held to the tool's schema.
/// </summary>
/// <remarks>
/// Decorator (Gang of Four), on Microsoft.Extensions.AI's own <see cref="DelegatingAIFunction"/>, as a tool that waits
/// to be found is: the tool's name, schema and method pass through, and only what the adapter reads is added.
/// </remarks>
internal sealed class StrictFunction(AIFunction inner) : DelegatingAIFunction(inner)
{
    /// <summary>The key the SDK's adapter reads a tool's <c>strict</c> from (its <c>Tool.Strict</c>).</summary>
    private const string StrictKey = "Strict";

    /// <summary>The tool's own properties, and the one that makes it strict.</summary>
    public override IReadOnlyDictionary<string, object?> AdditionalProperties { get; } =
        new Dictionary<string, object?>(inner.AdditionalProperties) { [StrictKey] = true };
}
