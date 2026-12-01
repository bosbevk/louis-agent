using LouisAgent.Accounts.External;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Accounts.Config;

/// <summary>
/// The accounts' settings, the host's <c>Accounts</c> section, read once at start-up: a blank value counts as no
/// value, and every value is trimmed. They are read before the host's services are built, since without a database
/// no account service is registered at all.
/// </summary>
/// <param name="SqlUrl">
/// The accounts database's connection string (<c>Accounts:SqlUrl</c>, a secret); without it there are no accounts and
/// no account routes.
/// </param>
/// <param name="DefaultTenant">
/// The tenant a request lands in when no tenant row names its host (<c>Accounts:DefaultTenant</c>, else <c>site</c>);
/// its row is made at start-up if it's missing.
/// </param>
/// <param name="CookieDomain">
/// The domain the sign-in cookie is set for (<c>Accounts:CookieDomain</c>); unset, the request's own host.
/// </param>
/// <param name="Google">Google's keys (<c>Accounts:Google:ClientId</c> and <c>ClientSecret</c>).</param>
/// <param name="Microsoft">Microsoft's (<c>Accounts:Microsoft:ClientId</c> and <c>ClientSecret</c>).</param>
/// <param name="LinkedIn">LinkedIn's (<c>Accounts:LinkedIn:ClientId</c> and <c>ClientSecret</c>).</param>
public sealed record AccountsOptions(
    string? SqlUrl,
    string DefaultTenant,
    string? CookieDomain,
    ProviderKeys? Google = null,
    ProviderKeys? Microsoft = null,
    ProviderKeys? LinkedIn = null)
{
    /// <summary>The section the settings are read from.</summary>
    public const string Section = "Accounts";

    /// <summary>The tenant every account is in until a host picks another.</summary>
    public const string DefaultTenantId = "site";

    /// <summary>Whether this instance has accounts at all.</summary>
    public bool Enabled => SqlUrl is not null;

    /// <summary>The settings in the host's <c>Accounts</c> section, with the defaults filled in.</summary>
    public static AccountsOptions From(IConfiguration configuration)
    {
        var section = configuration.GetSection(Section);

        // A blank setting is the same as a missing one; anything else comes back trimmed.
        string? Get(string key) => string.IsNullOrWhiteSpace(section[key]) ? null : section[key]!.Trim();

        // A provider's two keys, under its own name.
        ProviderKeys Keys(string provider) =>
            new(Get($"{provider}:{nameof(ProviderKeys.ClientId)}"),
                Get($"{provider}:{nameof(ProviderKeys.ClientSecret)}"));

        return new AccountsOptions(
            Get(nameof(SqlUrl)),
            Get(nameof(DefaultTenant))?.ToLowerInvariant() ?? DefaultTenantId,
            Get(nameof(CookieDomain)),
            Keys(nameof(Google)),
            Keys(nameof(Microsoft)),
            Keys(nameof(LinkedIn)));
    }
}
