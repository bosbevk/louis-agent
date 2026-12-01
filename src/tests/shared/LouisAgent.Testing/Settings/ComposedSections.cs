using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Testing.Settings;

/// <summary>
/// The sections a program's composition binds, read from a builder of the program's own kind with nothing in its
/// configuration, never built or run, and never reading a .env file: no real secret can reach a test.
/// </summary>
public static class ComposedSections
{
    /// <summary>The setting that tells a host where its .env files are, read before any file.</summary>
    private const string ConfigDirectory = "CONFIG_DIRECTORY";

    /// <summary>What this composition binds on this builder, its configuration emptied first.</summary>
    public static IReadOnlyList<BoundSection> Of(IHostApplicationBuilder builder, Action<LouisAgentBuilder> compose)
    {
        // An empty folder as the config folder, so the host finds no .env file to load, then the old value back.
        string? kept = Environment.GetEnvironmentVariable(ConfigDirectory);
        var empty = Directory.CreateTempSubdirectory("no-env-");
        Environment.SetEnvironmentVariable(ConfigDirectory, empty.FullName);
        try
        {
            builder.Configuration.Sources.Clear();
            builder.AddLouisAgent(compose);
            return Sections.BoundIn(builder.Services);
        }
        finally
        {
            Environment.SetEnvironmentVariable(ConfigDirectory, kept);
            empty.Delete(recursive: true);
        }
    }
}
