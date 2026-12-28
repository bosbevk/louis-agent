using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.External;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Config;
using LouisAgent.Accounts.Operators;
using LouisAgent.Accounts.Passkeys;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace LouisAgent.Accounts.Config;

/// <summary>
/// The checks of the accounts' settings as the host starts: a database address the SQL client can read, the times and
/// the number in their ranges, and each sign-in provider given both its keys or neither, each failure naming its
/// key.
/// </summary>
public sealed class AccountsOptionsChecks : IValidateOptions<AccountsOptions>
{
    /// <summary>Every failure in the settings, or success when there is none.</summary>
    public ValidateOptionsResult Validate(string? name, AccountsOptions options)
    {
        string?[] failures =
        [
            UnreadableSqlUrl(options.SqlUrl),
            SignInKeysCheckTime.RefusalOf(options.CheckTimeout),
            PasskeyLimit.RefusalOf(options.PasskeysAllowed),
            SecondStepAge.RefusalOf(options.LongestSecondStep),
            SecondStepAge.RecoveryRefusalOf(options.LongestRecovery),
            HalfSet(nameof(AccountsOptions.Google), options.Google),
            HalfSet(nameof(AccountsOptions.Microsoft), options.Microsoft),
            HalfSet(nameof(AccountsOptions.LinkedIn), options.LinkedIn)
        ];
        var found = failures.OfType<string>().ToList();
        return found.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(found);
    }

    /// <summary>Why the SQL client can't read the address, or none when it can or none is given.</summary>
    private static string? UnreadableSqlUrl(string? sqlUrl)
    {
        if (sqlUrl is null) return null;
        try
        {
            _ = new SqlConnectionStringBuilder(sqlUrl);
            return null;
        }
        catch (ArgumentException unreadable)
        {
            var reason = new SqlUrlUnreadableHoles(unreadable.Message);
            return MessageText.Format(AccountErrorMessage.SqlUrlUnreadable, reason);
        }
    }

    /// <summary>The failure of a provider given one of its keys without the other, or none.</summary>
    private static string? HalfSet(string provider, ProviderKeys keys)
    {
        if (keys.IsSet || keys is { ClientId: null, ClientSecret: null }) return null;
        var half = new ProviderHalfSetHoles(provider);
        return MessageText.Format(AccountErrorMessage.ProviderHalfSet, half);
    }
}
