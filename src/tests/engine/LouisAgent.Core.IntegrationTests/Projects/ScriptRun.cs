namespace LouisAgent.Core.IntegrationTests.Projects;

/// <summary>How a script of the publish workflow ended: its exit code, and what it wrote on each stream.</summary>
internal sealed record ScriptRun(int ExitCode, string Output, string Error);
