using LouisAgent.Accounts.Config;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Accounts.Tests.Config;

/// <summary>
/// The accounts' settings are the host's <c>Accounts</c> section: a blank value counts as none, every value is
/// trimmed, and with no database there are no accounts.
/// </summary>
public class AccountsOptionsTests
{
    /// <summary>The setting that says how long each check of the keys' folder may take.</summary>
    private const string CheckTimeout = "Accounts:SignInKeysCheckTimeout";

    /// <summary>With nothing set there are no accounts.</summary>
    [Test]
    public void NothingSet_MeansNoAccounts()
    {
        var options = AccountsOptions.From(Settings());

        Assert.That((options.Enabled, options.SqlUrl), Is.EqualTo((false, (string?)null)));
    }

    /// <summary>A database address of spaces is no address.</summary>
    [Test]
    public void ABlankUrl_IsNoUrl() =>
        Assert.That(AccountsOptions.From(Settings(("Accounts:SqlUrl", "   "))).Enabled, Is.False);

    /// <summary>The word that a copy was taken stands empty until a person gives it, and then it is no word.</summary>
    [Test]
    public void ABlankWord_IsNoWord() =>
        Assert.That(AccountsOptions.From(Settings(("Accounts:CopyTakenBefore", ""))).CopyTakenBefore, Is.Null);

    /// <summary>The keys' folder stands empty in a program's settings until a place names one.</summary>
    [Test]
    public void ABlankKeysFolder_IsNoFolder() =>
        Assert.That(AccountsOptions.From(Settings(("Accounts:SignInKeysDirectory", " "))).SignInKeysDirectory, Is.Null);

    /// <summary>The start waits ten seconds for each check of the keys' folder unless the settings say otherwise.</summary>
    [TestCase(null, 10)]
    [TestCase("", 10)]
    [TestCase("00:00:25", 25)]
    public void TheCheckTimeout_IsTheOneGiven_ElseTenSeconds(string? given, int seconds)
    {
        var settings = given is null ? Settings() : Settings((CheckTimeout, given));

        Assert.That(AccountsOptions.From(settings).SignInKeysCheckTimeout, Is.EqualTo(TimeSpan.FromSeconds(seconds)));
    }

    /// <summary>A text that is no time is refused with the range it may have, the words for "never" among them.</summary>
    [TestCase("infinite")]
    [TestCase("ten seconds")]
    [TestCase("∞")]
    [TestCase(" ")]
    public void ACheckTimeoutThatIsNoTime_IsRefused_WithItsRange(string given) =>
        Assert.That(() => AccountsOptions.From(Settings((CheckTimeout, given))),
            Throws.InvalidOperationException.With.Message.Contains($"{CheckTimeout} is '{given}'")
                .And.Message.Contains("from 00:00:01 to 00:01:00"));

    /// <summary>
    /// The operators keep the places they have in the settings, blanks too, so a line about one names its key; who
    /// they are is each once, however it is written.
    /// </summary>
    [Test]
    public void TheOperators_AreReadInTheirPlaces()
    {
        var options = AccountsOptions.From(Settings(("Accounts:Operators:0", " an-id "), ("Accounts:Operators:1", ""),
            ("Accounts:Operators:2", "AN-ID"), ("Accounts:Operators:3", "another")));

        Assert.Multiple(() =>
        {
            Assert.That(options.Operators, Is.EqualTo(new[] { "an-id", "", "AN-ID", "another" }));
            Assert.That(options.OperatorIds, Is.EquivalentTo(new[] { "an-id", "another" }));
            Assert.That(AccountsOptions.From(Settings(("Accounts:Operators", ""))).Operators, Is.Empty);
            Assert.That(AccountsOptions.From(Settings()).Operators, Is.Empty);
        });
    }

    /// <summary>Every setting is read from the section and trimmed.</summary>
    [Test]
    public void EverySetting_IsReadAndTrimmed()
    {
        var options = AccountsOptions.From(Settings(
            ("Accounts:SqlUrl", " Server=sql;Database=accounts "),
            ("Accounts:CopyTakenBefore", " 20270101000000_AnUpgrade "),
            ("Accounts:SignInKeysDirectory", " /sign-in-keys ")));

        Assert.Multiple(() =>
        {
            Assert.That(options.SignInKeysDirectory, Is.EqualTo("/sign-in-keys"));
            Assert.That(options.CopyTakenBefore, Is.EqualTo("20270101000000_AnUpgrade"));
            Assert.That(options.SqlUrl, Is.EqualTo("Server=sql;Database=accounts"));
            Assert.That(options.Enabled, Is.True);
        });
    }

    /// <summary>A host's configuration holding only the settings given.</summary>
    internal static IConfiguration Settings(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
}
