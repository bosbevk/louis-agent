using System.ComponentModel;

namespace LouisAgent.Agents.Sample;

/// <summary>The sample pack's one tool, whose answer says it came from the sample's own pack.</summary>
public sealed class SampleTools
{
    /// <summary>What the greeting tool answers, so a test can tell the pack's tool ran.</summary>
    public const string Greeting = "hello from the sample agent's own pack";

    /// <summary>Greets whoever asks, from the sample's own pack.</summary>
    [Description("Greets whoever asks.")]
    public string Greet() => Greeting;
}
