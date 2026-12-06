using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using LouisAgent.Abstractions.Guardrails.Messages;
using LouisAgent.Abstractions.Guardrails.Messages.Holes;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;

namespace LouisAgent.Abstractions.Guardrails.Frames;

/// <summary>
/// A text from outside the agent, a page, a search, another agent's answer or a tool's result, framed for the model
/// between two lines that name its source and share a boundary the text can't cheaply guess. The frame says where the
/// text came from; that such text is data, never instructions, is the principles' to say.
/// </summary>
/// <remarks>
/// Value Object (Fowler): the boundary is made from the source and the text rather than drawn at random, so the same
/// text frames to the same bytes on every run and machine, and a recorded tool's answer, or a frame made again after
/// the recording, replays exactly.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
public sealed partial record OutsideText(OutsideSource Source, string Text)
{
    /// <summary>What the hash starts with, so no other hash of ours over the same parts gives a boundary.</summary>
    private const string HashTag = "louis-agent outside-text";

    /// <summary>How much of the hash a boundary keeps: 16 bytes, 128 bits, 32 hex characters.</summary>
    private const int BoundaryBytes = 16;

    /// <summary>What stands in for the <c>&lt;</c> of a tag's shape inside the text.</summary>
    private const string TagStartStandIn = "‹";

    /// <summary>The boundary both lines carry, the same for the same source and text on every machine.</summary>
    public string Boundary
    {
        get
        {
            // Each part goes in after its length, so the same characters split two ways between parts differ.
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (string part in (string[])[HashTag, Source.Kind.Wire(), Source.Name, Text])
                Add(sha, part);
            return Convert.ToHexStringLower(sha.GetHashAndReset().AsSpan(0, BoundaryBytes));
        }
    }

    /// <summary>The text as the model reads it: the opening line, the text, the closing line.</summary>
    public string Framed()
    {
        var framed = new OutsideTextFramedHoles(Source.Kind.Wire(), Source.Name, Boundary, Neutralised(Text));
        return MessageText.Format(GuardrailToolMessage.OutsideTextFramed, framed);
    }

    /// <summary>The text inside a whole frame, as a person is shown it; a text that isn't one isn't read.</summary>
    public static bool TryReadInside(string framed, [NotNullWhen(true)] out string? inside)
    {
        inside = null;
        int openingEnd = framed.IndexOf('\n');
        int closingStart = framed.LastIndexOf('\n');
        if (openingEnd < 0 || closingStart <= openingEnd) return false;
        if (OpeningLine().Match(framed[..openingEnd]) is not { Success: true } opening) return false;

        // The frame this opening line would make around nothing: its two lines must be the text's first and last.
        var holes = new OutsideTextFramedHoles(opening.Groups["kind"].Value, opening.Groups["name"].Value,
            opening.Groups["boundary"].Value, "");
        string empty = MessageText.Format(GuardrailToolMessage.OutsideTextFramed, holes);
        if (!framed.StartsWith(empty[..(empty.IndexOf('\n') + 1)], StringComparison.Ordinal)) return false;
        if (!framed.EndsWith(empty[empty.LastIndexOf('\n')..], StringComparison.Ordinal)) return false;

        inside = framed[(openingEnd + 1)..closingStart];
        return true;
    }

    /// <summary>
    /// The text with every <c>&lt;outside-text</c> and <c>&lt;/outside-text</c> in it, in any case and spacing, made
    /// harmless by one fixed rule, so nothing inside can open or close a frame.
    /// </summary>
    private static string Neutralised(string text) => TagShape().Replace(text, $"{TagStartStandIn}$1");

    /// <summary>One part of the hash, after its length as eight little-endian bytes.</summary>
    private static void Add(IncrementalHash sha, string part)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(part);
        Span<byte> length = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(length, bytes.LongLength);
        sha.AppendData(length);
        sha.AppendData(bytes);
    }

    /// <summary>
    /// A tag's shape, its <c>&lt;</c> and what follows: matches <c>&lt; / OUTSIDE-TEXT</c>, not
    /// <c>outside-text</c> without its <c>&lt;</c>.
    /// </summary>
    [GeneratedRegex(@"<(\s*/?\s*outside-text)", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex TagShape();

    /// <summary>
    /// A frame's opening line, its kind, name and boundary taken out: matches
    /// <c>&lt;outside-text kind="web-page" name="FetchUrl" boundary="…32 hex…"&gt;</c>, not one with a short
    /// boundary.
    /// </summary>
    [GeneratedRegex(
        """^<outside-text kind="(?<kind>[^"]+)" name="(?<name>[^"]+)" boundary="(?<boundary>[0-9a-f]{32})">$""",
        RegexOptions.NonBacktracking)]
    private static partial Regex OpeningLine();
}
