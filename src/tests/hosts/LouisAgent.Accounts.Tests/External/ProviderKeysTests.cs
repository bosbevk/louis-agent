using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.External;
using LouisAgent.Accounts.Tests.Config;
using LouisAgent.Choices;

namespace LouisAgent.Accounts.Tests.External;

/// <summary>A provider is on only with both keys, read under its own name; its wire name is its one name.</summary>
public class ProviderKeysTests
{
    /// <summary>A provider is on only when both its keys are set.</summary>
    [TestCase("id", "secret", true)]
    [TestCase("id", null, false)]
    [TestCase(null, "secret", false)]
    [TestCase("  ", "secret", false)]
    [TestCase(null, null, false)]
    public void BothKeys_OrNothing(string? id, string? secret, bool expected) =>
        Assert.That(new ProviderKeys { ClientId = id, ClientSecret = secret }.IsSet, Is.EqualTo(expected));

    /// <summary>Each provider's keys are read under its own name in the accounts' section, trimmed.</summary>
    [Test]
    public void TheKeys_AreReadUnderOnePrefixEach()
    {
        var options = AccountsOptions.From(AccountsOptionsTests.Settings(
            ("Accounts:Google:ClientId", " g-id "),
            ("Accounts:Google:ClientSecret", "g-secret"),
            ("Accounts:LinkedIn:ClientId", "l-id")));

        Assert.Multiple(() =>
        {
            Assert.That((options.Google.ClientId, options.Google.ClientSecret), Is.EqualTo(("g-id", "g-secret")));
            Assert.That(options.Google.IsSet, Is.True);
            Assert.That(options.Microsoft.IsSet, Is.False);
            Assert.That(options.LinkedIn.IsSet, Is.False, "a secret is missing");
        });
    }

    /// <summary>A provider's wire name is its sign-in scheme and its route.</summary>
    [TestCase(ExternalProvider.Google, "google")]
    [TestCase(ExternalProvider.Microsoft, "microsoft")]
    [TestCase(ExternalProvider.LinkedIn, "linkedin")]
    [TestCase(ExternalProvider.Facebook, "facebook")]
    [TestCase(ExternalProvider.X, "x")]
    public void AProvidersWireName_IsItsSchemeAndItsRoute(ExternalProvider provider, string wire) =>
        Assert.That(provider.Wire(), Is.EqualTo(wire));
}
