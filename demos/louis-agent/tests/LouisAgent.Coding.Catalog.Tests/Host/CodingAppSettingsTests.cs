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

    /// <summary>A blank any coding program's file holds means none, read as if the key weren't there.</summary>
    [Test]
    public void ABlankInEachAppSettings_IsNone() =>
        Assert.Multiple(() =>
        {
            Assert.That(BlankSettings.Differences(WebApplication.CreateBuilder, CodingApiComposition.Compose,
                FileOf("LouisAgent.CodingApi")), Is.Empty);
            Assert.That(BlankSettings.Differences(ConsoleBuilder, CodingCliComposition.Compose,
                FileOf("LouisAgent.CodingCli")), Is.Empty);
            Assert.That(BlankSettings.Differences(ConsoleBuilder, CodingAcpComposition.Compose,
                FileOf("LouisAgent.CodingAcp")), Is.Empty);
            Assert.That(BlankSettings.Differences(ConsoleBuilder, CodingMcpComposition.Compose,
                FileOf("LouisAgent.CodingMcp")), Is.Empty);
        });

    /// <summary>Every choice a coding program binds is read by name and never as a number.</summary>
    [Test]
    public void EveryChoiceEachProgramBinds_IsReadByName() =>
        Assert.That(new[]
        {
            ComposedSections.Of(WebApplication.CreateBuilder(), CodingApiComposition.Compose),
            ComposedSections.Of(ConsoleBuilder(), CodingCliComposition.Compose),
            ComposedSections.Of(ConsoleBuilder(), CodingAcpComposition.Compose),
            ComposedSections.Of(ConsoleBuilder(), CodingMcpComposition.Compose)
        }.SelectMany(BoundChoices.WithoutTheirConverter), Is.Empty);

    /// <summary>
    /// The program's file holds what its composition binds on a builder of its own kind, and runs a profile it lists.
    /// </summary>
    private static void AssertMatches(string program, IHostApplicationBuilder builder,
        Action<LouisAgentBuilder> compose)
    {
        var sections = ComposedSections.Of(builder, compose);

        var (kept, rendered) = AppSettingsDefaults.Golden(FileOf(program), sections);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.EqualTo(rendered));
            Assert.That(AppSettingsDefaults.RunsAListedProfile(kept), Is.True, "Llm:Profile names a listed profile");
        });
    }

    /// <summary>A coding program's committed appsettings.json.</summary>
    private static string FileOf(string program) =>
        Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/hosts", program, "appsettings.json");

    /// <summary>.NET's console host builder, as the terminal, Rider's and the MCP server's programs make it.</summary>
    private static HostApplicationBuilder ConsoleBuilder() =>
        Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
}
