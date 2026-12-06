using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs.Sequences;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Sequences.Inputs;

namespace LouisAgent.Core.Delegation.Sequences;

/// <summary>
/// What the next step of a sequence is sent, as the sequence's <see cref="StepInput"/> says, within the host's limit
/// for a step's input. Until a step has answered, that is the first message: the first step always gets it.
/// </summary>
/// <remarks>
/// A switch expression on the enum, one arm per value, read like a table (ADR 0051). Each value is a line or two of
/// text and is switched on here only, so a Strategy class per value would be three classes for three lines; Fowler's
/// Replace Conditional with Polymorphism pays when the same switch repeats, and this one doesn't.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0117-one-address-for-every-agent-call.md">ADR 0117: one address for every agent call</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals</seealso>
internal static class StepMessage
{
    /// <summary>The message for the next step, from the first message and the steps done so far.</summary>
    public static string For(DelegationLimits limits, StepInput input, string firstMessage,
        IReadOnlyList<StepOutcome> done)
    {
        // A step that failed and was left out has no answer to pass on.
        var answered = done.Where(step => !step.Failed).ToList();
        if (answered.Count == 0) return firstMessage;

        return input switch
        {
            StepInput.FirstMessageAndPreviousAnswer => Fitted(limits, answered[^1],
                answer => WithPrevious(firstMessage, answered[^1].Address, answer)),
            StepInput.WholeConversation => WithEvery(limits, firstMessage, answered),
            StepInput.PreviousAnswer => Fitted(limits, answered[^1], answer => answer),
            _ => throw new ArgumentOutOfRangeException(nameof(input), input, null)
        };
    }

    /// <summary>A step's answer framed as that step's, named by its address.</summary>
    public static string Framed(StepOutcome step, string answer) =>
        new OutsideText(new OutsideSource(OutsideSourceKind.SequenceStep, step.Address), answer).Framed();

    /// <summary>
    /// The first message, then the answers so far in order, each under the step that gave it; over the limit, the
    /// oldest are left out whole, and the newest, which always stays, is cut if it still doesn't fit.
    /// </summary>
    private static string WithEvery(DelegationLimits limits, string firstMessage, IReadOnlyList<StepOutcome> answered)
    {
        for (int dropped = 0; dropped < answered.Count - 1; dropped++)
        {
            string whole = Every(limits, firstMessage, answered, dropped, Framed(answered[^1], answered[^1].Answer));
            if (whole.Length <= limits.SequenceStepInputCharacters) return whole;
        }

        int older = answered.Count - 1;
        return Fitted(limits, answered[^1], newest => Every(limits, firstMessage, answered, older, newest));
    }

    /// <summary>
    /// The first message and the answers from the one after those left out, the newest given as it is to be sent,
    /// with a line counting what was left out.
    /// </summary>
    private static string Every(DelegationLimits limits, string firstMessage, IReadOnlyList<StepOutcome> answered,
        int leftOut, string newest)
    {
        var kept = answered.Skip(leftOut).SkipLast(1).Select(step => Answered(step.Address, Framed(step, step.Answer)))
            .Append(Answered(answered[^1].Address, newest));
        string answers = string.Join("\n\n", kept);
        if (leftOut > 0)
        {
            var dropped = new SequenceAnswersLeftOutHoles(limits.SequenceStepInputCharacters, leftOut);
            answers = $"{MessageText.Format(SequenceToolMessage.SequenceAnswersLeftOut, dropped)}\n\n{answers}";
        }

        var input = new SequenceStepsSoFarHoles(firstMessage, answers);
        return MessageText.Format(SequenceToolMessage.SequenceStepsSoFar, input);
    }

    /// <summary>
    /// The message around a step's framed answer, within the limit: over it, the answer's text is cut from its end
    /// before it is framed, so the frame still closes, and a line after the frame says how much was kept.
    /// </summary>
    private static string Fitted(DelegationLimits limits, StepOutcome step, Func<string, string> around)
    {
        int limit = limits.SequenceStepInputCharacters;
        string whole = around(Framed(step, step.Answer));
        if (whole.Length <= limit) return whole;

        // The frame's length is the text's plus its two lines, so cutting the text by what is over, and by the
        // longest the cut's own line can be, brings the whole within the limit.
        int total = step.Answer.Length;
        var longest = new SequenceAnswerCutHoles(limit, total, total);
        int room = total - (whole.Length - limit) - MessageText.Format(SequenceToolMessage.SequenceAnswerCut, longest)
            .Length - 1;
        int kept = Math.Clamp(room, 0, total);
        var cut = new SequenceAnswerCutHoles(limit, kept, total);
        string cutLine = MessageText.Format(SequenceToolMessage.SequenceAnswerCut, cut);
        return around($"{Framed(step, step.Answer[..kept])}\n{cutLine}");
    }

    /// <summary>One framed answer under the step that gave it.</summary>
    private static string Answered(string address, string framed)
    {
        var answered = new SequenceStepAnsweredHoles(address, framed);
        return MessageText.Format(SequenceToolMessage.SequenceStepAnswered, answered);
    }

    /// <summary>The first message with the framed answer of the step before under it.</summary>
    private static string WithPrevious(string firstMessage, string address, string framed)
    {
        var input = new SequenceStepInputHoles(firstMessage, address, framed);
        return MessageText.Format(SequenceToolMessage.SequenceStepInput, input);
    }
}
