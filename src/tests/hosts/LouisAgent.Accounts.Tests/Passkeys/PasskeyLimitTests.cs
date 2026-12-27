using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Accounts.Tests.Passkeys;

/// <summary>
/// The setting that says how many passkeys an account may have: its default, its range, and that a host given any
/// other value doesn't start.
/// </summary>
public class PasskeyLimitTests
{
    private const string Setting = "Accounts:MaxPasskeys";

    /// <summary>The number given is the one used, both ends of the range among them; none given is ten.</summary>
    [TestCase(null, 10)]
    [TestCase("", 10)]
    [TestCase("1", 1)]
    [TestCase("25", 25)]
    [TestCase("50", 50)]
    public void TheNumberGiven_IsUsed_ElseTen(string? given, int most)
    {
        var options = AccountsOptions.From(Settings(given));

        Assert.That(options.MaxPasskeys, Is.EqualTo(most));
        Assert.That(new AccountsOptionsChecks().Validate(null, options).Succeeded, Is.True);
    }

    /// <summary>A text that is no whole number is refused with the setting, what was given, and the range.</summary>
    [TestCase("ten")]
    [TestCase("unlimited")]
    [TestCase("1.5")]
    [TestCase("0x10")]
    [TestCase("99999999999")]
    [TestCase(" ")]
    public void ATextThatIsNoWholeNumber_IsRefused_WithItsRange(string given) =>
        Assert.That(() => AccountsOptions.From(Settings(given)),
            Throws.InvalidOperationException.With.Message.Contains($"{Setting} is '{given}'")
                .And.Message.Contains("from 1 to 50"));

    /// <summary>
    /// A number outside the range fails the settings' check, and stops a host put together by hand as well, before
    /// its database is touched. No number means "no limit".
    /// </summary>
    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(51)]
    [TestCase(int.MaxValue)]
    public void ANumberOutOfRange_StopsTheStart_WithItsRange(int given)
    {
        var options = new AccountsOptions { SqlUrl = "Server=nowhere", MaxPasskeys = given };
        var builder = WebApplication.CreateBuilder();
        builder.AddLouisAgentAccounts(options);
        using var app = builder.Build();

        Assert.Multiple(() =>
        {
            Assert.That(new AccountsOptionsChecks().Validate(null, options).FailureMessage,
                Does.Contain($"{Setting} is '{given}'").And.Contain("from 1 to 50"));
            Assert.That(() => app.UseLouisAgentAccounts(ChildAccount.Host),
                Throws.InvalidOperationException.With.Message.Contains($"{Setting} is '{given}'"));
        });
    }

    /// <summary>A host's settings with this value, or with none.</summary>
    private static IConfiguration Settings(string? given) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { [Setting] = given }).Build();
}
