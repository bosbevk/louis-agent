using LouisAgent.Core.Config.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Testing.Settings;

/// <summary>The sections a host's builder bound, read back from its services.</summary>
public static class Sections
{
    /// <summary>Every section the builder recorded on these services, in the order it bound them.</summary>
    public static IReadOnlyList<BoundSection> BoundIn(IServiceCollection services) =>
        [.. services.Select(service => service.ImplementationInstance).OfType<BoundSection>()];

    /// <summary>
    /// Each section once, a type bound to it twice kept once; two types bound to one section fail, naming the section
    /// and both, since a file or a check written from them could only show one.
    /// </summary>
    public static IReadOnlyList<BoundSection> DropRepeats(IEnumerable<BoundSection> sections)
    {
        var once = sections.Distinct().ToList();
        var shared = once.GroupBy(bound => bound.Section).FirstOrDefault(section => section.Count() > 1);
        if (shared is null) return once;

        string types = string.Join(", ", shared.Select(bound => bound.Options.Name));
        throw new InvalidOperationException($"The section {shared.Key} is bound by more than one type: {types}.");
    }
}
