using LouisAgent.Abstractions.Tools;
using LouisAgent.Accounts.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Accounts.Tests.Operators;

/// <summary>
/// The setting that says how long a second step opens the operator's doors: its default, its range, and that a host
/// given any other value doesn't start.
/// </summary>
public class SecondStepAgeTests
{
    private const string Setting = "Accounts:SecondStepMaxAge";

    /// <summary>The range, as a refusal names it.</summary>
    private const string Range = "from 00:05:00 to 1.00:00:00";

    /// <summary>The time given is the one used, both ends of the range too; none given is twelve hours.</summary>
    [TestCase(null, 720)]
    [TestCase("", 720)]
    [TestCase("00:05:00", 5)]
    [TestCase("08:00:00", 480)]
    [TestCase("1.00:00:00", 1440)]
    public void TheTimeGiven_IsUsed_ElseTwelveHours(string? given, int minutes)
    {
        var options = AccountsOptions.From(Settings(given));

        Assert.That(options.SecondStepMaxAge, Is.EqualTo(TimeSpan.FromMinutes(minutes)));
        Assert.That(new AccountsOptionsChecks().Validate(null, options).Succeeded, Is.True);
    }

    /// <summary>A text that is no time is refused with the setting, what was given, and the range.</summary>
    [TestCase("twelve hours")]
    [TestCase("never")]
    [TestCase("infinite")]
    [TestCase(" ")]
    public void ATextThatIsNoTime_IsRefused_WithItsRange(string given) =>
        Assert.That(() => AccountsOptions.From(Settings(given)),
            Throws.InvalidOperationException.With.Message.Contains($"{Setting} is '{given}'")
                .And.Message.Contains(Range));

    /// <summary>
    /// A time outside the range fails the settings' check, and stops a host put together by hand as well, before its
    /// database is touched. A bare number is days, so it is refused too.
    /// </summary>
    [TestCase("00:00:00")]
    [TestCase("00:04:59")]
    [TestCase("1.00:00:01")]
    [TestCase("-08:00:00")]
    [TestCase("12")]
    public void ATimeOutOfRange_StopsTheStart_WithItsRange(string given)
    {
        var options = AccountsOptions.From(Settings(given));
        options.SqlUrl = "Server=nowhere";
        var builder = WebApplication.CreateBuilder();
        builder.AddLouisAgentAccounts(options);
        using var app = builder.Build();

        Assert.Multiple(() =>
        {
            Assert.That(new AccountsOptionsChecks().Validate(null, options).FailureMessage,
                Does.Contain(Setting).And.Contain(Range));
            Assert.That(() => app.UseLouisAgentAccounts(ChildAccount.Host),
                Throws.InvalidOperationException.With.Message.Contains(Setting));
        });
    }

    /// <summary>A host's settings with this value, or with none.</summary>
    private static IConfiguration Settings(string? given) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { [Setting] = given }).Build();
}
