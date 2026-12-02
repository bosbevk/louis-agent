using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Testing.Settings;

/// <summary>
/// The sections a program's composition binds, read from a builder of the program's own kind with nothing in its
/// configuration, never built or run: no real secret can reach a test.
/// </summary>
public static class ComposedSections
{
    /// <summary>What this composition binds on this builder, its configuration emptied first.</summary>
    public static IReadOnlyList<BoundSection> Of(IHostApplicationBuilder builder, Action<LouisAgentBuilder> compose)
    {
        builder.Configuration.Sources.Clear();
        builder.AddLouisAgent(compose);
        return Sections.BoundIn(builder.Services);
    }
}
