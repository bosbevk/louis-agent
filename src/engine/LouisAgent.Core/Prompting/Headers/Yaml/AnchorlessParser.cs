using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace LouisAgent.Core.Prompting.Headers.Yaml;

/// <summary>
/// Reads a header's YAML and stops with the given refusal at the first anchor or alias, so every value a header gives
/// stands where it is read.
/// </summary>
/// <remarks>
/// Decorator over YamlDotNet's parser: the loader asks it for the next piece as it would ask any parser, so the check
/// sees each piece before anything is made of it, and the text is read once.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0049-nothing-is-compatible-before-a-sale.md">ADR 0049: nothing is backward compatible until something is sold</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0063-a-prompt-says-what-it-is.md">ADR 0063: a prompt says what it is</seealso>
internal sealed class AnchorlessParser(IParser parser, PromptHeaderException refusal) : IParser
{
    /// <inheritdoc />
    public ParsingEvent? Current => parser.Current;

    /// <inheritdoc />
    /// <exception cref="PromptHeaderException">The next piece has an anchor or is an alias.</exception>
    public bool MoveNext()
    {
        bool moved = parser.MoveNext();
        if (parser.Current is AnchorAlias or NodeEvent { Anchor.IsEmpty: false }) throw refusal;

        return moved;
    }
}
