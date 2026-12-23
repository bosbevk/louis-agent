using System.Reflection;
using LouisAgent.Core.Agent;

namespace LouisAgent.Cli.Looks;

/// <summary>The version of louis-agent a chat runs on: the engine's, as its package was released.</summary>
internal static class FrameworkVersion
{
    /// <summary>What a build puts between a version and the commit it was made from.</summary>
    private const char BeforeHash = '+';

    /// <summary>The engine's own version, or nothing when it was built without one.</summary>
    public static string Read() => Shorten(typeof(AgentEngine).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "");

    /// <summary>The version without the commit it was built from.</summary>
    public static string Shorten(string version) => version.Split(BeforeHash)[0];
}
