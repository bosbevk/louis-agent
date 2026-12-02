using LouisAgent.Acp;
using LouisAgent.Acp.Rider;
using LouisAgent.Coding;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Ollama;
using LouisAgent.Core.OpenAi;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;

namespace LouisAgent.CodingAcp;

/// <summary>
/// The coding agent inside Rider: the ACP server's limits, the model providers, web access, telemetry, Rider's own
/// tools and the console, a push that waits for a person, and what this demo's catalogue names.
/// </summary>
public static class CodingAcpComposition
{
    /// <summary>Names the host's parts and its catalogue on the builder.</summary>
    public static void Compose(LouisAgentBuilder agent) => agent
        .Acp()
        .Anthropic().Ollama().OpenAi()
        .Web().Telemetry().RiderTools().Console()
        .Approvals(AskBeforePush.Instance)
        .AddCoding();
}
