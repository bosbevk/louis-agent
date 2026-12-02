using LouisAgent.Abstractions.Packs;
using LouisAgent.Choices;
using LouisAgent.Packs.Calculator;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Agents.Sample;

/// <summary>Who the sample agent is: it uses its own pack and the framework's calculator.</summary>
public sealed class SampleIdentity : IAgentIdentity
{
    /// <summary>The sample agent's name.</summary>
    public string Name => "sample";

    /// <summary>No prompts of its own: a test asks it in no voice.</summary>
    public IFileProvider Prompts => SamplePack.SamplePrompts;

    /// <summary>Its own pack and the calculator, by their names.</summary>
    public IReadOnlyList<string> Packs => [SamplePack.Toolset, CalculatorToolset.Calculator.Wire()];
}
