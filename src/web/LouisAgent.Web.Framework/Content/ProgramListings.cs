namespace LouisAgent.Web.Framework.Content;

/// <summary>
/// The programs the framework's pages show, each the real lines from a program in the repo, so a page never shows code
/// that no longer runs: a test holds each to its file.
/// </summary>
public static class ProgramListings
{
    /// <summary>
    /// The coding agent's whole composition file, its usings and all: everything a program of your own names to start
    /// an agent in the terminal, the one method its <c>Program.cs</c> hands to the builder.
    /// </summary>
    public const string CodingAgentProgram =
        $"""
         using LouisAgent.Coding;
         using LouisAgent.Core.Anthropic;
         using LouisAgent.Core.Hosting.Builder;
         using LouisAgent.Core.Ollama;
         using LouisAgent.Core.OpenAi;
         using LouisAgent.Core.Telemetry;
         using LouisAgent.Core.Web;

         namespace LouisAgent.CodingCli;

         {RunTheCodingAgent}
         """;

    /// <summary>
    /// The coding agent's composition in the terminal, from its own file: the host's parts and its catalogue named once
    /// on the builder.
    /// </summary>
    public const string RunTheCodingAgent =
        """
        /// <summary>
        /// The coding agent in the terminal: the model providers, web access, telemetry and the console, a push that waits
        /// for a person, and what this demo's catalogue names.
        /// </summary>
        public static class CodingCliComposition
        {
            /// <summary>Names the host's parts and its catalogue on the builder.</summary>
            public static void Compose(LouisAgentBuilder agent) => agent
                .Anthropic().Ollama().OpenAi()
                .Web().Telemetry().Console()
                .Approvals(AskBeforePush.Instance)
                .AddCoding();
        }
        """;
}
