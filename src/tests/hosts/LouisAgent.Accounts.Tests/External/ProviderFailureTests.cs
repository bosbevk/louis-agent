using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.External;

namespace LouisAgent.Accounts.Tests.External;

/// <summary>
/// A browser that comes back from a provider without a sign-in lands on the sign-in page, which says it didn't work.
/// </summary>
public class ProviderFailureTests
{
    private static readonly ProviderKeys Keys = new() { ClientId = "id", ClientSecret = "secret" };

    /// <summary>Every provider there is, so one added later is asked too.</summary>
    private static readonly string[] Providers =
        [.. ExternalProviders.Of(new AccountsOptions()).Select(provider => provider.Label)];

    /// <summary>
    /// The person said no there, the browser brings no state or another one, the provider doesn't take the code, or
    /// somebody just opens the address: one answer to all of them.
    /// </summary>
    [Test, Combinatorial]
    public async Task ComingBackWithoutASignIn_LandsOnTheSignInPage(
        [ValueSource(nameof(Providers))] string label,
        [Values("", "?state=", "?code=a-code", "?code=a-code&state=another", "?code=a-code&state=%FF%00%ef%bf%be",
            "?error=access_denied&state=STATE", "?error=server_error&state=STATE", "?state=STATE",
            "?code=a-code&state=STATE")]
        string query)
    {
        var options = new AccountsOptions { Google = Keys, Microsoft = Keys, LinkedIn = Keys };
        var provider = ExternalProviders.Of(options).Single(one => one.Label == label);

        Assert.That(await ProviderRoundTrip.FailAsync(provider, query), Is.EqualTo("/login?failed=external"));
    }
}
