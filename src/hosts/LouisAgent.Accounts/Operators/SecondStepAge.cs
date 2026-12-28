using System.Globalization;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Operators;

namespace LouisAgent.Accounts.Operators;

/// <summary>
/// How long a second step opens the operator's doors, and how long a recovery code's sign-in may set up a new one:
/// their defaults and their range, and the refusal of any other value, so no setting makes either last for ever.
/// </summary>
/// <seealso href="https://pages.nist.gov/800-63-4/sp800-63b.html">NIST SP 800-63B-4: the times after which to sign in again</seealso>
internal static class SecondStepAge
{
    /// <summary>
    /// The time when the settings name none: a working day, and the longest NIST allows at its highest level.
    /// </summary>
    public static readonly TimeSpan Default = TimeSpan.FromHours(12);

    /// <summary>
    /// The time for a recovery code's sign-in when the settings name none: enough to put an app on a new phone.
    /// </summary>
    public static readonly TimeSpan RecoveryDefault = TimeSpan.FromHours(1);

    /// <summary>The shortest: less would ask for a new sign-in in the middle of a page's work.</summary>
    private static readonly TimeSpan Shortest = TimeSpan.FromMinutes(5);

    /// <summary>The longest, which is what NIST advises where two steps are asked for.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromHours(24);

    /// <summary>Why a second step can't last this long, with the range it must be in; none when it can.</summary>
    public static string? RefusalOf(TimeSpan given) => Check(given, AccountErrorMessage.SecondStepMaxAgeOutOfRange);

    /// <summary>Why this text is no time for a second step, with the range; none when it is one, or is empty.</summary>
    public static string? RefusalOf(string? text) => Check(text, AccountErrorMessage.SecondStepMaxAgeOutOfRange);

    /// <summary>Why the way back can't stay open this long, with the range it must be in; none when it can.</summary>
    public static string? RecoveryRefusalOf(TimeSpan given) =>
        Check(given, AccountErrorMessage.RecoveryMaxAgeOutOfRange);

    /// <summary>Why this text is no time for the way back, with the range; none when it is one, or is empty.</summary>
    public static string? RecoveryRefusalOf(string? text) => Check(text, AccountErrorMessage.RecoveryMaxAgeOutOfRange);

    /// <summary>The refusal of a time outside the range, in the words that name its setting.</summary>
    private static string? Check(TimeSpan given, AccountErrorMessage refusal) => given >= Shortest && given <= Longest
        ? null
        : Refuse(given.ToString("c", CultureInfo.InvariantCulture), refusal);

    /// <summary>The refusal of a text that is no time, in the words that name its setting.</summary>
    private static string? Check(string? text, AccountErrorMessage refusal) =>
        string.IsNullOrEmpty(text) || TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out _)
            ? null
            : Refuse(text, refusal);

    /// <summary>The refusal of what was given, naming the setting and its range.</summary>
    private static string Refuse(string given, AccountErrorMessage refusal) =>
        MessageText.Format(refusal, new SecondStepMaxAgeHoles(given, Shortest, Longest));
}
