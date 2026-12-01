using LouisAgent.Api.Config.Limits;

namespace LouisAgent.Api.Sessions.Prompts;

/// <summary>
/// An attached text cut to the host's length: what a chat keeps and the model reads, and how long it was, so a
/// session and its prompt cut the same way and one file can't fill an asked agent's context.
/// </summary>
/// <remarks>
/// A value type for the idea (Ask the type): the rule lives here once, and the session that keeps an attachment and
/// the prompt that shows it both ask it, rather than each cutting where it stands.
/// </remarks>
/// <param name="Kept">The text kept: the whole when it fits, else its start.</param>
/// <param name="Whole">How long the text was, in characters.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
internal sealed record AttachmentCut(string Kept, int Whole)
{
    /// <summary>Whether part of the text was left out.</summary>
    public bool IsCut => Kept.Length < Whole;

    /// <summary>The text cut at the host's attachment length.</summary>
    public static AttachmentCut Of(string text, ApiLimits limits) =>
        new(text.Length <= limits.AttachmentCharacters ? text : text[..limits.AttachmentCharacters], text.Length);
}
