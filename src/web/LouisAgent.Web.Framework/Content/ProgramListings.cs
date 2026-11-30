namespace LouisAgent.Web.Framework.Content;

/// <summary>
/// The programs the framework's pages show, each the real lines from a program in the repo, so a page never shows code
/// that no longer runs: a test holds each to its file.
/// </summary>
public static class ProgramListings
{
    /// <summary>
    /// The coding agent's whole <c>Program.cs</c>, its usings and all: everything a program of your own needs to start
    /// an agent in the terminal.
    /// </summary>
    public const string CodingAgentProgram =
        $"""
         using LouisAgent.Cli;
         using LouisAgent.Coding;
         using LouisAgent.Core.Anthropic;
         using LouisAgent.Core.Hosting.Builder;
         using LouisAgent.Core.Ollama;
         using LouisAgent.Core.OpenAi;
         using LouisAgent.Core.Telemetry;
         using LouisAgent.Core.Web;
         using Microsoft.Extensions.Hosting;

         // Usage: LouisAgent.CodingCli [prompt]. It loads what this demo's catalogue names, and a push waits for a person.
         {RunTheCodingAgent}
         """;

    /// <summary>
    /// The lines that start the coding agent in the terminal, from its own <c>Program.cs</c>: the host's parts and its
    /// catalogue named once on the builder, then the host it made run as a chat.
    /// </summary>
    public const string RunTheCodingAgent =
        """
        // No args for the builder: they are the prompt, never the host's settings.
        var builder = Host.CreateApplicationBuilder();
        builder.AddLouisAgent(agent => agent
            .Anthropic().Ollama().OpenAi()
            .Web().Telemetry().Console()
            .Approvals(AskBeforePush.Instance)
            .AddCatalog(CodingCatalog.Create()));
        await builder.Build().RunCliAsync(args);
        """;
}
