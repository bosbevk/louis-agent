using LouisAgent.Abstractions.Packs;
using LouisAgent.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Core.Mcp.Tests.Hosting.Pictures;

/// <summary>
/// A made-up pack with one tool that looks at a picture, built on the model the host hands a pack's tool. It names no
/// server: it reaches a picture only by its file's name.
/// </summary>
public sealed class PicturePack(IChatClient model) : IAgentPack
{
    /// <summary>The pack's name, and its one toolset's.</summary>
    public const string PackName = "picture";

    /// <summary>Its prompts: none, held as one provider so the run registers it once, before any prompt is read.</summary>
    public static readonly IFileProvider Guides = new FakePrompts(new Dictionary<string, string>());

    /// <inheritdoc/>
    public string Name => PackName;

    /// <inheritdoc/>
    public IReadOnlyList<PackToolset> Toolsets { get; } =
    [
        FakePack.Toolset(PackName, typeof(PictureTools), context => [new PictureTools(model, context.Files)])
            with
            {
                Skill = null
            }
    ];

    /// <inheritdoc/>
    public IReadOnlyList<string> Requires => [];

    /// <inheritdoc/>
    public IFileProvider Prompts => Guides;
}
