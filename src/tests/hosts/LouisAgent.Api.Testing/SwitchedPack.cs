using LouisAgent.Abstractions.Packs;

namespace LouisAgent.Api.Testing;

/// <summary>
/// A pack whose one toolset a test switches off and on again, as a setting taken away from a host does, so a chat
/// that opened on it can't open while it is off.
/// </summary>
internal sealed class SwitchedPack
{
    /// <summary>The pack's name, and its toolset's, as a chat names it.</summary>
    public const string Name = "lantern";

    /// <summary>The setting the toolset misses while it is off, which the refusal names.</summary>
    public const string Setting = "LANTERN_URL";

    /// <summary>Whether the toolset misses its setting now.</summary>
    public bool IsOff { get; set; }

    /// <summary>The pack, for a host's catalogue.</summary>
    public IAgentPack Pack { get; }

    /// <summary>The pack, switched on.</summary>
    public SwitchedPack()
    {
        // It loads no skill, so no test has to register its prompts before the first one is read.
        var toolset = FakePack.Toolset(Name, typeof(FakeShopTools), _ => [new FakeShopTools()]) with
        {
            Skill = null,
            MissingSettings = _ => IsOff ? [Setting] : []
        };
        Pack = new FakePack(Name, [toolset]);
    }
}
