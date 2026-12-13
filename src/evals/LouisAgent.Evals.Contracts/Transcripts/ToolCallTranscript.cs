namespace LouisAgent.Evals.Contracts.Transcripts;

/// <summary>
/// One tool call in a turn: the tool, what the agent sent it, and what it gave back as the agent got it.
/// </summary>
/// <param name="Tool">The tool's name.</param>
/// <param name="Input">What the agent sent the tool, as its JSON arguments.</param>
/// <param name="Result">What the tool gave back, whole, as the agent got it.</param>
/// <param name="Failed">Whether the call failed.</param>
/// <param name="RanOn">
/// The pair, as people say it (<c>haiku at low</c>), each agent this call asked ran on, in order; none when the call
/// asked no agent or no asked agent named its pair.
/// </param>
public sealed record ToolCallTranscript(
    string Tool,
    string Input,
    string Result,
    bool Failed = false,
    IReadOnlyList<string>? RanOn = null)
{
    /// <summary>The same call: the same words, and the same pairs in the same order, compared as text.</summary>
    public bool Equals(ToolCallTranscript? other) =>
        other is not null && Tool == other.Tool && Input == other.Input && Result == other.Result &&
        Failed == other.Failed && (RanOn is null ? other.RanOn is null : other.RanOn?.SequenceEqual(RanOn) == true);

    /// <summary>A hash that agrees with <see cref="Equals(ToolCallTranscript?)"/>.</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Tool);
        hash.Add(Input);
        hash.Add(Result);
        hash.Add(Failed);
        foreach (string pair in RanOn ?? []) hash.Add(pair);
        return hash.ToHashCode();
    }
}
