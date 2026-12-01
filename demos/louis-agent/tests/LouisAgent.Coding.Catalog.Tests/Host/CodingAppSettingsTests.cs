using LouisAgent.CodingAcp;
using LouisAgent.CodingApi;
using LouisAgent.CodingCli;
using LouisAgent.CodingMcp;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Coding.Catalog.Tests.Host;

/// <summary>
/// Each coding program's appsettings.json names every setting its host can be given, each at its default, from what
/// its composition binds. Golden files: <c>LOUIS_UPDATE_GOLDEN=1</c> writes them again, and their diff is the review.
/// </summary>
public class CodingAppSettingsTests
{
    /// <summary>The coding API's file, from its web host's composition.</summary>
    [Test]
    public void TheApisAppSettings_HoldEverySettingAtItsDefault() =>
        AssertMatches("LouisAgent.CodingApi", WebApplication.CreateBuilder(), CodingApiComposition.Compose);

    /// <summary>The terminal's file, from its console host's composition.</summary>
    [Test]
    public void TheCliAppSettings_HoldEverySettingAtItsDefault() =>
        AssertMatches("LouisAgent.CodingCli", ConsoleBuilder(), CodingCliComposition.Compose);

    /// <summary>Rider's file, from its console host's composition.</summary>
    [Test]
    public void TheAcpAppSettings_HoldEverySettingAtItsDefault() =>
        AssertMatches("LouisAgent.CodingAcp", ConsoleBuilder(), CodingAcpComposition.Compose);

    /// <summary>The MCP server's file, from the console host stdio runs on.</summary>
    [Test]
    public void TheMcpAppSettings_HoldEverySettingAtItsDefault() =>
        AssertMatches("LouisAgent.CodingMcp", ConsoleBuilder(), CodingMcpComposition.Compose);

    /// <summary>
    /// The program's file holds what its composition binds on a builder of its own kind, and runs a profile it lists.
    /// </summary>
    private static void AssertMatches(string program, IHostApplicationBuilder builder,
        Action<LouisAgentBuilder> compose)
    {
        var sections = ComposedSections.Of(builder, compose);
        string file = Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/hosts", program, "appsettings.json");

        var (kept, rendered) = AppSettingsDefaults.Golden(file, sections);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.EqualTo(rendered));
            Assert.That(AppSettingsDefaults.RunsAListedProfile(kept), Is.True, "Llm:Profile names a listed profile");
        });
    }

    /// <summary>.NET's console host builder, as the terminal, Rider's and the MCP server's programs make it.</summary>
    private static HostApplicationBuilder ConsoleBuilder() =>
        Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
}
