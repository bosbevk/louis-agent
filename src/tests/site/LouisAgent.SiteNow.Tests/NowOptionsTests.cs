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

    [Test]
    public void TheNotionToken_IsReadAndTrimmed()
    {
        var options = Bound(NowOptions.NotionApiTokenSetting, " ntn_read_only ");

        Assert.That(options.NotionApiToken, Is.EqualTo("ntn_read_only"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void BlankTokens_AreUnset(string? value)
    {
        var options = Bound(NowOptions.NotionApiTokenSetting, value);

        Assert.That(options.NotionApiToken, Is.Null);
    }

    [Test]
    public void DataSourceIds_AreBound()
    {
        var options = new ConfigurationBuilder()
            .AddInMemoryCollection([
                new(NowOptions.TasksDataSourceIdSetting, "432c96bc-6641-8076-87b2-000b56bcd16a"),
                new(NowOptions.DocsDataSourceIdSetting, "432c96bc-6641-8095-9152-000bdd4997e5")
            ])
            .Build()
            .GetSection(NowOptions.Section).Get<NowOptions>() ?? NowOptions.Unset;

        Assert.Multiple(() =>
        {
            Assert.That(options.TasksDataSourceId, Is.EqualTo("432c96bc-6641-8076-87b2-000b56bcd16a"));
            Assert.That(options.DocsDataSourceId, Is.EqualTo("432c96bc-6641-8095-9152-000bdd4997e5"));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void BlankDataSourceIds_AreUnset(string? value)
    {
        var options = new NowOptions { TasksDataSourceId = value, DocsDataSourceId = value };

        Assert.Multiple(() =>
        {
            Assert.That(options.TasksDataSourceId, Is.Null);
            Assert.That(options.DocsDataSourceId, Is.Null);
        });
    }

    [Test]
    public void WrittenOut_NeitherTokenIsShown()
    {
        var options = new NowOptions { GitHubToken = "gh_secret", NotionApiToken = "ntn_secret" };

        Assert.Multiple(() =>
        {
            Assert.That(options.ToString(), Does.Not.Contain("gh_secret"));
            Assert.That(options.ToString(), Does.Not.Contain("ntn_secret"));
        });
    }

    private static NowOptions Bound(string setting, string? value) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>(setting, value)])
            .Build()
            .GetSection(NowOptions.Section).Get<NowOptions>() ?? NowOptions.Unset;
}
