using LouisAgent.Abstractions.Packs;
using LouisAgent.Choices;
using LouisAgent.Packs.Calculator;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Agents.Sample;

/// <summary>A second sample agent, which shares the calculator with the first.</summary>
public sealed class SecondSampleIdentity : IAgentIdentity
{
    /// <summary>The second sample agent's name.</summary>
    public string Name => "second-sample";

    /// <summary>No prompts of its own.</summary>
    public IFileProvider Prompts => SamplePack.SamplePrompts;

    /// <summary>The calculator only, by its name.</summary>
    public IReadOnlyList<string> Packs => [CalculatorToolset.Calculator.Wire()];
}
