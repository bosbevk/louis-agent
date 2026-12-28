using System.Globalization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Config;

namespace LouisAgent.Accounts.Passkeys;

/// <summary>
/// The most passkeys an account may have: its default and its range, and the refusal of any other value, so no
/// setting leaves the limit out.
/// </summary>
internal static class PasskeyLimit
{
    /// <summary>The most an account may have when the settings name no number, as in Microsoft's template.</summary>
    public const int Default = 10;

    /// <summary>The lowest the setting goes: with none, no one could add a passkey at all.</summary>
    private const int Lowest = 1;

    /// <summary>The highest: far more than a person has devices to keep one on.</summary>
    private const int Highest = 50;

    /// <summary>Why this number can't be used, with the range it must be in; none when it can.</summary>
    public static string? RefusalOf(int given) =>
        given is >= Lowest and <= Highest ? null : Refuse(given.ToString(CultureInfo.InvariantCulture));

    /// <summary>Why this text is no whole number, with the range it must be in; none when it is one, or empty.</summary>
    public static string? RefusalOf(string? text) =>
        string.IsNullOrEmpty(text) || int.TryParse(text, CultureInfo.InvariantCulture, out _) ? null : Refuse(text);

    /// <summary>The refusal of what was given, naming the setting and its range.</summary>
    private static string Refuse(string given)
    {
        var range = new MaxPasskeysHoles(given, Lowest, Highest);
        return MessageText.Format(AccountErrorMessage.MaxPasskeysOutOfRange, range);
    }
}
