namespace LouisAgent.Abstractions.Tools;

/// <summary>
/// Marks a tool that asks the person something, as the site pack's <c>Offer</c> does: once it succeeds, the engine
/// ends the turn there, so the model waits for their answer. Its words to the person travel in the call itself, in
/// the parameter named <see cref="Answer"/>, so they reach the person exactly as written on every model.
/// </summary>
/// <remarks>
/// A marker the engine reads, as it reads <c>[Description]</c>: a pack stays plain tools with no reference to the
/// engine's chat client, and an MCP client, which can't end a turn, ignores it (ADR 0028).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
[AttributeUsage(AttributeTargets.Method)]
public sealed class EndsTurnAttribute : Attribute
{
    /// <summary>The name of the parameter that holds the whole answer the person reads with the question.</summary>
    public const string Answer = "answer";
}
