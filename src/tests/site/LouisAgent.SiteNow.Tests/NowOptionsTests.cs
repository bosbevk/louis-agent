using Microsoft.Extensions.Configuration;

namespace LouisAgent.SiteNow.Tests;

public class NowOptionsTests
{
    [Test]
    public void TheGitHubToken_IsReadAndTrimmed()
    {
        var options = Bound(NowOptions.GitHubTokenSetting, " a-read-only-token ");

        Assert.That(options.GitHubToken, Is.EqualTo("a-read-only-token"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void BlankToken_IsUnset(string? value) =>
        Assert.That(Bound(NowOptions.GitHubTokenSetting, value).HasGitHubToken, Is.False);

    [Test]
    public void PrintedOptions_OmitTheToken() =>
        Assert.That(Bound(NowOptions.GitHubTokenSetting, "test-token").ToString(), Does.Not.Contain("test-token"));

    private static NowOptions Bound(string setting, string? value) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>(setting, value)])
            .Build()
            .GetSection(NowOptions.Section).Get<NowOptions>() ?? NowOptions.Unset;
}
