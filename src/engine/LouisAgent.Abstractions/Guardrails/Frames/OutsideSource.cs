using LouisAgent.Abstractions.Guardrails.Messages;
using LouisAgent.Abstractions.Guardrails.Messages.Holes;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Abstractions.Guardrails.Frames;

/// <summary>
/// Where a framed text came from, as the frame's opening line says it: a kind of ours, and a name our code chose, such
/// as a tool's name or an agent's address. A name that could break the line is refused, so the line only ever holds
/// what we control.
/// </summary>
/// <remarks>
/// Value Object (Fowler): one that exists has a name of the allowed shape, so the frame writes it as it is and nothing
/// past here checks it again.
/// </remarks>
public sealed record OutsideSource
{
    /// <summary>The longest a name may be, as long as an agent's address may be.</summary>
    public const int MaxNameLength = 64;

    /// <summary>A source of this kind and name; a name with anything but the allowed characters is refused.</summary>
    public OutsideSource(OutsideSourceKind kind, string name)
    {
        var refused = new OutsideSourceNameRefusedHoles(name, MaxNameLength);
        if (!IsName(name))
            throw new ArgumentException(MessageText.Format(GuardrailErrorMessage.OutsideSourceNameRefused, refused),
                nameof(name));

        Kind = kind;
        Name = name;
    }

    /// <summary>What kind of thing the text came from.</summary>
    public OutsideSourceKind Kind { get; }

    /// <summary>Which one of its kind: the tool, the agent or the step.</summary>
    public string Name { get; }

    /// <summary>A name: ASCII letters, digits and <c>- _ . :</c>, none of which can close a quote or a tag.</summary>
    private static bool IsName(string name) =>
        name is { Length: > 0 and <= MaxNameLength } &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':');
}
