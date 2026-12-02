using LouisAgent.Abstractions.Packs;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Agents.Sample;

/// <summary>The sample agent's own pack: one toolset with one tool, needing no setting.</summary>
public sealed class SamplePack : IAgentPack
{
    /// <summary>The pack's name and its one toolset's, which the sample identity names.</summary>
    public const string Toolset = "sample";

    /// <summary>
    /// The sample's prompts, none, as one source for its pack and its identities, so a host that registers them before
    /// the first read and a pack made later name the same source.
    /// </summary>
    public static IFileProvider SamplePrompts { get; } = new NullFileProvider();

    /// <summary>The pack's name.</summary>
    public string Name => Toolset;

    /// <summary>The one toolset: the greeting tool.</summary>
    public IReadOnlyList<PackToolset> Toolsets { get; } =
    [
        new(Toolset, "A greeting from the sample agent's own pack", Skill: null,
            MissingSettings: _ => [], CreateTools: _ => [new SampleTools()], ToolTypes: [typeof(SampleTools)]),
    ];

    /// <summary>No prompts of its own.</summary>
    public IFileProvider Prompts => SamplePrompts;

    /// <summary>No other pack.</summary>
    public IReadOnlyList<string> Requires => [];
}
