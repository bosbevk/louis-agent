namespace LouisAgent.Web.Text;

/// <summary>
/// The words of the whole talk over the agent's bar (F134.3 to F134.5): its button, its heading and its close, the
/// count of its answers, and at its foot the visitor's day (F7.1). A site may set its own, as it sets the chat's.
/// </summary>
/// <remarks>
/// Extract Class (Fowler): the talk's words were a part of <see cref="ChatText"/>, which grew past the size a file may
/// be; they change together, for the talk, and the chat's words hold them as <see cref="ChatText.Talk"/>, so every
/// part that reads them still has them where it had the chat's.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0034-code-a-person-can-maintain.md">ADR 0034: code a person can maintain</seealso>
public sealed class TalkText
{
    /// <summary>The caption's button that opens the whole talk (F134.3).</summary>
    public string Open { get; init; } = "Show the whole talk";

    /// <summary>The whole talk's close, read aloud and as its tip (F134.3).</summary>
    public string Close { get; init; } = "Fold the talk";

    /// <summary>The heading over the whole talk (F134.4).</summary>
    public string Title { get; init; } = "The talk so far";

    /// <summary>One answer, or several, as the agent bar's total counts them (F134.5).</summary>
    public string AnswerOne { get; init; } = "answer";

    public string AnswerMany { get; init; } = "answers";

    /// <summary>A visitor's day at the talk's foot (F7.1): what they spent today, with no limit set.</summary>
    public string TodayUse { get; init; } = "You've used {0} today";

    /// <summary>A visitor's day at the talk's foot (F7.1): what they spent today, against their limit.</summary>
    public string TodayUseOfLimit { get; init; } = "You've used {0} of your {1} today";

    /// <summary>"2 answers" in this language.</summary>
    public string Answers(int count) => $"{count} {(count == 1 ? AnswerOne : AnswerMany)}";

    /// <summary>"You've used R0.42 of your R5.00 today" in this language, without the limit when none is set.</summary>
    public string TodaysUse(string spent, string? limit) =>
        limit is null ? string.Format(TodayUse, spent) : string.Format(TodayUseOfLimit, spent, limit);
}
