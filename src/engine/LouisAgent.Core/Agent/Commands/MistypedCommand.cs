using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Messages.Holes.Commands;

namespace LouisAgent.Core.Agent.Commands;

/// <summary>
/// Tells a command typed wrong from a message for the model, and answers it with the command it looks like. It only
/// names that command, since a person who meant another must not have it run for them.
/// </summary>
internal static class MistypedCommand
{
    /// <summary>What the person reads, or null when it is a message for the model.</summary>
    /// <param name="typed">The first word of what was typed, which opens with a slash and is no command.</param>
    /// <param name="standsAlone">Nothing was typed after it.</param>
    public static string? AnswerFor(string typed, bool standsAlone)
    {
        if (!IsShapedAsACommand(typed)) return null;
        if (FindNearest(typed) is { } nearest)
        {
            var mistyped = new MistypedCommandHoles(typed, nearest);
            return MessageText.Format(UserText.MistypedCommand, mistyped);
        }

        if (!standsAlone) return null;
        var unknown = new UnknownCommandHoles(typed);
        return MessageText.Format(UserText.UnknownCommand, unknown);
    }

    /// <summary>
    /// Nothing but letters after the slash, unlike a path or a file's name. Only a to z, since the answer repeats the
    /// word and some letters of other scripts draw nothing at all.
    /// </summary>
    private static bool IsShapedAsACommand(string typed) => typed.Skip(1).All(char.IsAsciiLetter);

    /// <summary>The name of the command one slip away; none when no command is that near.</summary>
    private static string? FindNearest(string typed) =>
        SettingChoice.Names<UserCommand>().FirstOrDefault(name => IsOneSlipFrom(typed.ToLowerInvariant(), name));

    /// <summary>
    /// The two differ by one slip of the fingers: a letter too many, one missing, one wrong, or two swapped.
    /// </summary>
    private static bool IsOneSlipFrom(string typed, string name)
    {
        // Past what both open with, the slip comes first, so what follows it must be the same.
        int shared = typed.AsSpan().CommonPrefixLength(name);
        string typedRest = typed[shared..];
        string nameRest = name[shared..];

        bool isOneTooMany = typedRest.Length > 0 && typedRest[1..] == nameRest;
        bool isOneMissing = nameRest.Length > 0 && typedRest == nameRest[1..];
        bool isOneWrong = typedRest.Length > 0 && nameRest.Length > 0 && typedRest[1..] == nameRest[1..];
        bool areTwoSwapped = typedRest is [var first, var second, .. var typedAfter] &&
                             nameRest is [var one, var two, .. var nameAfter] &&
                             first == two && second == one && typedAfter == nameAfter;
        return isOneTooMany || isOneMissing || isOneWrong || areTwoSwapped;
    }
}
