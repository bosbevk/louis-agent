using Microsoft.Extensions.Configuration;

namespace LouisAgent.SiteNow.Tests;

/// <summary>
/// The /now reader's one setting, the GitHub token, is read from the host's <c>Now</c> section: set, it is kept;
/// blank or missing, there is none. The options never show the token when they are written out.
/// </summary>
public class NowOptionsTests
{
    /// <summary>The token the host was given is the one the reader sends, without the spaces around it.</summary>
    [Test]
    public void TheToken_IsReadFromItsSetting()
    {
        var options = Bound(" a-read-only-token ");

        Assert.That(options.GitHubToken, Is.EqualTo("a-read-only-token"));
    }

    /// <summary>A blank or missing setting means no token, so GitHub is read as anyone reads it.</summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void ABlankSetting_IsNoToken(string? value)
    {
        var options = Bound(value);

        Assert.That(options.GitHubToken, Is.Null);
    }

    /// <summary>
    /// Written out, as a log or a debugger would, the options say a token is set but never what it is.
    /// </summary>
    [Test]
    public void WrittenOut_TheTokenIsNotShown()
    {
        var options = new NowOptions { GitHubToken = "a-read-only-token" };

        Assert.That(options.ToString(), Does.Not.Contain("a-read-only-token"));
    }

    /// <summary>The options bound, as the part binds them, from a configuration holding only the token.</summary>
    private static NowOptions Bound(string? value) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>(NowOptions.GitHubTokenSetting, value)])
            .Build()
            .GetSection(NowOptions.Section).Get<NowOptions>() ?? NowOptions.Unset;
}
