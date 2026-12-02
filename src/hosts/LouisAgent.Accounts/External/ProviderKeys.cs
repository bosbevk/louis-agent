using LouisAgent.Abstractions.Settings;

namespace LouisAgent.Accounts.External;

/// <summary>
/// What a provider's app registration gives us: the client id and its secret, each trimmed and none when blank. A
/// provider is on only when both are set.
/// </summary>
public sealed class ProviderKeys
{
    private string? _clientId;
    private string? _clientSecret;

    /// <summary>The app registration's client id.</summary>
    public string? ClientId
    {
        get => _clientId;
        set => _clientId = SettingText.Given(value);
    }

    /// <summary>Its secret.</summary>
    public string? ClientSecret
    {
        get => _clientSecret;
        set => _clientSecret = SettingText.Given(value);
    }

    /// <summary>Whether the instance has what the provider needs.</summary>
    public bool IsSet => ClientId is not null && ClientSecret is not null;
}
