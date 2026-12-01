namespace LouisAgent.Accounts.Config;

/// <summary>
/// What an accounts setting's text means once it's bound: trimmed, and none when it's blank, since appsettings names
/// a setting it leaves empty, a secret among them.
/// </summary>
internal static class AccountsText
{
    /// <summary>The text given, trimmed, or none when it's blank.</summary>
    public static string? Given(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
