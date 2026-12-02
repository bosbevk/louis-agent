using LouisAgent.Abstractions.Settings;
using LouisAgent.Accounts.External;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Accounts.Config;

/// <summary>
/// The accounts' settings, the host's <c>Accounts</c> section, read once as the host is composed, since without a
/// database no account service is registered at all. Every value is trimmed, and a blank one counts as none.
/// </summary>
public sealed class AccountsOptions
{
    private string? _sqlUrl;
    private string _defaultTenant = DefaultTenantId;
    private string? _cookieDomain;

    /// <summary>The section the settings are read from.</summary>
    public const string Section = "Accounts";

    /// <summary>The tenant every account is in until a host picks another.</summary>
    public const string DefaultTenantId = "site";

    /// <summary>The accounts database's connection string, a secret; without it there are no accounts.</summary>
    public string? SqlUrl
    {
        get => _sqlUrl;
        set => _sqlUrl = SettingText.Given(value);
    }

    /// <summary>
    /// The tenant a request lands in when no tenant row names its host, lower case as a row names it; its row is made
    /// at start-up if it's missing.
    /// </summary>
    public string DefaultTenant
    {
        get => _defaultTenant;
        set => _defaultTenant = SettingText.Given(value)?.ToLowerInvariant() ?? DefaultTenantId;
    }

    /// <summary>The domain the sign-in cookie is set for; unset, the request's own host.</summary>
    public string? CookieDomain
    {
        get => _cookieDomain;
        set => _cookieDomain = SettingText.Given(value);
    }

    /// <summary>Google's keys.</summary>
    public ProviderKeys Google { get; set; } = new();

    /// <summary>Microsoft's keys.</summary>
    public ProviderKeys Microsoft { get; set; } = new();

    /// <summary>LinkedIn's keys.</summary>
    public ProviderKeys LinkedIn { get; set; } = new();

    /// <summary>Whether this instance has accounts at all.</summary>
    public bool Enabled => SqlUrl is not null;

    /// <summary>The settings in the host's <c>Accounts</c> section, defaults kept for what it doesn't set.</summary>
    public static AccountsOptions From(IConfiguration configuration)
    {
        var options = new AccountsOptions();
        configuration.GetSection(Section).Bind(options);
        return options;
    }
}
