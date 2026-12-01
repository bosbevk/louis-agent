using LouisAgent.Core.Config.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Testing.Settings;

/// <summary>The sections a host's builder bound, read back from its services.</summary>
public static class Sections
{
    /// <summary>Every section the builder recorded on these services, in the order it bound them.</summary>
    public static IReadOnlyList<BoundSection> BoundIn(IServiceCollection services) =>
        [.. services.Select(service => service.ImplementationInstance).OfType<BoundSection>()];
}
