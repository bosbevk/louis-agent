using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Packs.Git.IntegrationTests;

/// <summary>
/// What "it's a framework of packages" means: a plain console app takes a pack from a feed, and nothing else.
/// </summary>
[Category("Integration")]
public class APackInstallsAsAPackageTests
{
    private static readonly TimeSpan Build = TimeSpan.FromMinutes(5);

    /// <summary>
    /// The app lists the pack's tools and finds its guide, with no engine anywhere in its dependencies.
    /// </summary>
    [Test]
    public void AConsoleApp_RunsAPackFromAPackage_WithoutTheEngine()
    {
        Outside.Tool(
            ProcessRunner.Run("dotnet", ["--version"], Path.GetTempPath(), TimeSpan.FromMinutes(1), ChildAccount.Host)
                .ExitCode == 0,
            "the .NET SDK isn't on this machine");
        string root = Directory.CreateTempSubdirectory("pack-proof-").FullName;
        try
        {
            // The three packages, into a feed of their own, at the 1.0.0 the app asks for: MinVer versions every
            // package from its tags, so the version is said here, as a release's tag would say it.
            string feed = Directory.CreateDirectory(Path.Combine(root, "feed")).FullName;
            foreach (string project in new[]
                     {
                         "src/engine/LouisAgent.Choices", "src/engine/LouisAgent.Abstractions",
                         "packs/tools/LouisAgent.Packs.Git",
                     })
                Assert.That(Run(TestPaths.RepoRoot, "pack", project, "-c", "Release", "-o", feed, "--nologo",
                    "-p:MinVerVersionOverride=1.0.0").ExitCode, Is.Zero);

            // An app that knows only the feed.
            string app = Directory.CreateDirectory(Path.Combine(root, "app")).FullName;
            File.WriteAllText(Path.Combine(app, "app.csproj"), """
                                                               <Project Sdk="Microsoft.NET.Sdk">
                                                                 <PropertyGroup>
                                                                   <OutputType>Exe</OutputType>
                                                                   <TargetFramework>net11.0</TargetFramework>
                                                                   <ImplicitUsings>enable</ImplicitUsings>
                                                                 </PropertyGroup>
                                                                 <ItemGroup>
                                                                   <PackageReference Include="LouisAgent.Packs.Git" Version="1.0.0" />
                                                                 </ItemGroup>
                                                               </Project>
                                                               """);
            File.WriteAllText(Path.Combine(app, "Program.cs"), """
                                                               using LouisAgent.Abstractions.Packs;
                                                               using LouisAgent.Packs.Git;

                                                               var pack = new GitPack();
                                                               var toolset = pack.Toolsets.Single();
                                                               Console.WriteLine(string.Join(",", toolset.ToolTypes!.Select(t => t.Name)));
                                                               Console.WriteLine(pack.Prompts.GetFileInfo(PackToolset.SkillFile(toolset.Skill!)).Exists);
                                                               """);
            File.WriteAllText(Path.Combine(app, "nuget.config"), $"""
                                                                  <configuration>
                                                                    <packageSources>
                                                                      <add key="local" value="{feed}" />
                                                                    </packageSources>
                                                                  </configuration>
                                                                  """);

            // Restored into a packages folder of its own, so a 1.0.0 an earlier run left in the machine's cache is never
            // used in place of what was just packed; --packages wins over NUGET_PACKAGES and every nuget.config.
            string packages = Path.Combine(root, "packages");
            var restored = Run(app, "restore", "--nologo", "--packages", packages);
            Assert.That(restored.ExitCode, Is.Zero, restored.Output);
            var result = Run(app, "run", "--nologo", "--no-restore");

            Assert.That(result.ExitCode, Is.Zero, result.Output);
            Assert.That(result.Output, Does.Contain("GitChangeTools").And.Contain("True"));
            string assets = File.ReadAllText(Path.Combine(app, "obj", "project.assets.json"));
            Assert.That(assets, Does.Not.Contain("LouisAgent.Core"), "a pack needs the contracts, never the engine");
            // The packages came from this run's feed, never a 1.0.0 an earlier run left in the machine's cache.
            Assert.That(assets, Does.Contain(JsonPath(packages)), "the app restored into its own packages folder");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A folder as project.assets.json writes it, its backslashes escaped.</summary>
    private static string JsonPath(string folder) => folder.Replace("\\", "\\\\");

    /// <summary>
    /// Runs the SDK in a folder, with no build helper left behind. MSBuild otherwise keeps a worker alive for 15
    /// minutes, and that worker holds our output pipe open, so the run doesn't end until the worker does.
    /// </summary>
    private static ProcessRunner.Result Run(string folder, params string[] arguments) =>
        ProcessRunner.Run("dotnet", [.. arguments, "-nodeReuse:false"], folder, Build, ChildAccount.Host);
}
