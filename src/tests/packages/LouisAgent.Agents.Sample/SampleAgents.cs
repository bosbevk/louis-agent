using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Packs.Calculator;

namespace LouisAgent.Agents.Sample;

/// <summary>
/// The sample agents, each added to a host with one line: the one method that knows what the agent needs.
/// </summary>
/// <remarks>
/// A Facade over an identity and its packs. Each method asks for its packs by type with no settings, so a pack two
/// agents share is held once, and a pack that takes settings is the host's instance.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class SampleAgents
{
    /// <summary>Adds the sample agent: its own pack, the calculator and its identity.</summary>
    public static LouisAgentBuilder AddSampleAgent(this LouisAgentBuilder agent) => agent
        .AddPack<SamplePack>()
        .AddPack<CalculatorPack>()
        .AddIdentity<SampleIdentity>();

    /// <summary>Adds the second sample agent: the calculator and its identity.</summary>
    public static LouisAgentBuilder AddSecondSampleAgent(this LouisAgentBuilder agent) => agent
        .AddPack<CalculatorPack>()
        .AddIdentity<SecondSampleIdentity>();
}
