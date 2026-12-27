using LouisAgent.Accounts.Config;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Accounts.Tests.Config;

/// <summary>
/// The accounts' settings are the host's <c>Accounts</c> section: a blank value counts as none, every value is
/// trimmed, and with no database there are no accounts.
/// </summary>
public class AccountsOptionsTests
{
    /// <summary>With nothing set there are no accounts.</summary>
    [Test]
    public void NothingSet_MeansNoAccounts()
    {
        var options = AccountsOptions.From(Settings());

        Assert.That((options.Enabled, options.CookieDomain), Is.EqualTo((false, (string?)null)));
    }

    /// <summary>A database address of spaces is no address.</summary>
    [Test]
    public void ABlankUrl_IsNoUrl() =>
        Assert.That(AccountsOptions.From(Settings(("Accounts:SqlUrl", "   "))).Enabled, Is.False);

    /// <summary>Every setting is read from the section and trimmed.</summary>
    [Test]
    public void EverySetting_IsReadAndTrimmed()
    {
        var options = AccountsOptions.From(Settings(
            ("Accounts:SqlUrl", " Server=sql;Database=accounts "),
            ("Accounts:CookieDomain", " .example.test ")));

        Assert.Multiple(() =>
        {
            Assert.That(options.SqlUrl, Is.EqualTo("Server=sql;Database=accounts"));
            Assert.That(options.CookieDomain, Is.EqualTo(".example.test"));
            Assert.That(options.Enabled, Is.True);
        });
    }

    /// <summary>A host's configuration holding only the settings given.</summary>
    internal static IConfiguration Settings(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
}
