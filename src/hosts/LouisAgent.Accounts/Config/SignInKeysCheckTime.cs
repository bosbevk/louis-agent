using System.Globalization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.SignInKeys;

namespace LouisAgent.Accounts.Config;

/// <summary>
/// How long each check of the sign-in keys' folder may take: its default and its range, and the refusal of any other
/// value, so none leaves the checks out.
/// </summary>
internal static class SignInKeysCheckTime
{
    /// <summary>The time a check gets when the settings name none.</summary>
    public static readonly TimeSpan Default = TimeSpan.FromSeconds(10);

    /// <summary>The shortest a check may be given, still enough to start a program.</summary>
    private static readonly TimeSpan Shortest = TimeSpan.FromSeconds(1);

    /// <summary>The longest, since the start asks several of them, one after the other.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(1);

    /// <summary>Why this time can't be used, with the range it must be in; none when it can.</summary>
    public static string? RefusalOf(TimeSpan given) =>
        given >= Shortest && given <= Longest ? null : Refuse(given.ToString("c", CultureInfo.InvariantCulture));

    /// <summary>Why this text is no time, with the range one must be in; none when it is one, or is empty.</summary>
    public static string? RefusalOf(string? text) =>
        string.IsNullOrEmpty(text) || TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out _)
            ? null
            : Refuse(text);

    /// <summary>The refusal of what was given, naming the setting and its range.</summary>
    private static string Refuse(string given)
    {
        var range = new SignInKeysCheckTimeoutHoles(given, Shortest, Longest);
        return MessageText.Format(AccountErrorMessage.SignInKeysCheckTimeoutOutOfRange, range);
    }
}
