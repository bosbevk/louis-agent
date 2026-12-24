using LouisAgent.Cli;
using LouisAgent.Coding;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Ollama;
using LouisAgent.Core.OpenAi;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;

namespace LouisAgent.CodingCli;

/// <summary>
/// The coding agent in the terminal: the model providers, web access, telemetry and the console with its lines above
/// what a person types, a push that waits for a person, and what this demo's catalogue names.
/// </summary>
public static class CodingCliComposition
{
    /// <summary>Names the host's parts and its catalogue on the builder.</summary>
    public static void Compose(LouisAgentBuilder agent) => agent
        .Anthropic().Ollama().OpenAi()
        .Web().Telemetry().Console().ChatLines()
        .Approvals(AskBeforePush.Instance)
        .AddCoding();
}
