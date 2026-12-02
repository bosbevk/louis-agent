using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.External;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Config;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace LouisAgent.Accounts.Config;

/// <summary>
/// The checks of the accounts' settings as the host starts: a database address the SQL client can read, each sign-in
/// provider given both its keys or neither, and a plain default tenant, each failure naming its key.
/// </summary>
public sealed class AccountsOptionsChecks : IValidateOptions<AccountsOptions>
{
    /// <summary>Every failure in the settings, or success when there is none.</summary>
    public ValidateOptionsResult Validate(string? name, AccountsOptions options)
    {
        string?[] failures =
        [
            UnreadableSqlUrl(options.SqlUrl),
            HalfSet(nameof(AccountsOptions.Google), options.Google),
            HalfSet(nameof(AccountsOptions.Microsoft), options.Microsoft),
            HalfSet(nameof(AccountsOptions.LinkedIn), options.LinkedIn),
            NotPlain(options.DefaultTenant)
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

    /// <summary>The failure of a default tenant that isn't a plain name, or none.</summary>
    private static string? NotPlain(string tenant)
    {
        if (tenant.Length > 0 && tenant.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-'))
            return null;
        var notPlain = new TenantNotPlainHoles(tenant);
        return MessageText.Format(AccountErrorMessage.TenantNotPlain, notPlain);
    }
}
