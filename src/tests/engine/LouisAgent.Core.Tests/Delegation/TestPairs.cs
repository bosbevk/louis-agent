using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Tests.Config.Settings;

namespace LouisAgent.Core.Tests.Delegation;

/// <summary>
/// The model pairs a delegation test's host offers: its own Anthropic profile at low, which it runs, and a local one
/// with thinking off. An ask of an agent here names the default unless the test is about another pair.
/// </summary>
internal static class TestPairs
{
    /// <summary>The model word of the host's own pair.</summary>
    public const string Model = "haiku";

    /// <summary>The effort word of the host's own pair.</summary>
    public const string Effort = "low";

    /// <summary>The host's pairs, its own marked as the default.</summary>
    public static readonly ModelPairs Host = BoundSettings.Llm(("Profile", "anthropic"),
        ("Profiles:anthropic:Alias", Model), ("Profiles:anthropic:Thinking", Effort),
        ("Profiles:ollama:Provider", "ollama"), ("Profiles:ollama:Alias", "qwen"),
        ("Profiles:ollama:Thinking", "off")).Pairs();
}
