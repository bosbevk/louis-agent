using LouisAgent.Abstractions.Packs.Imports;
using LouisAgent.Abstractions.Packs.Screens;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Abstractions.Packs;

/// <summary>
/// What an agent can do: one capability's toolsets, their guides, its own settings and state. A pack stays convertible
/// to an MCP server, both ways, so nothing here assumes it runs in this process:
/// <list type="bullet">
/// <item>Its list is fixed when it is built: its toolsets, and the names of their tools, never change afterwards.
/// Building it waits for nothing. The tools themselves are made when a chat opens, and another server's may arrive
/// later than the host's start: until then their toolset is off, and its reason says why.</item>
/// <item>Its tools take plain data (strings, numbers, booleans, enums, lists and records of those; a
/// <see cref="CancellationToken"/> when they wait) and return text. A failure is text with its reason, never a thrown
/// exception: in our own loop the model sees a thrown message, but served over MCP the SDK replaces it.</item>
/// <item>Whatever a tool reads from the session (the user's place) also arrives as a parameter; no description names an
/// identity.</item>
/// <item>It frames the outside data it returns and bounds its own output: calls served over MCP skip the engine's
/// guards.</item>
/// <item>Its guides are prose with no <c>## Skill:</c> procedures, so one can travel as an MCP server's
/// instructions.</item>
/// <item>It reads its own settings and core's shared services, names the packs it needs, and never references their
/// code.</item>
/// </list>
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0006-toolsets-per-session.md">ADR 0006: toolsets per session</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0027-engine-identities-and-packs.md">ADR 0027: engine, identities and packs</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
public interface IAgentPack
{
    /// <summary>"shops": lowercase letters, digits and dashes.</summary>
    string Name { get; }

    /// <summary>What a session can load from it, another MCP server's tools among them.</summary>
    IReadOnlyList<PackToolset> Toolsets { get; }

    /// <summary>
    /// Whether its toolsets come before the engine's own in a session's tools and prompt. The order is part of the
    /// prefix the model's cache keys on, so it stays fixed: general tools first, then the engine's, then a product's.
    /// </summary>
    bool ComesBeforeTheEngine => false;

    /// <summary>
    /// Its guides (<c>skills/{name}/SKILL.md</c>) and its roles; over MCP only its tools convert, and a role runs with
    /// the identity that loads it.
    /// </summary>
    IFileProvider Prompts { get; }

    /// <summary>Other packs, by name: cooking requires "recipes".</summary>
    IReadOnlyList<string> Requires { get; }

    /// <summary>
    /// The data it publishes for anyone to read, apart from its tools: none unless it says so.
    /// </summary>
    IReadOnlyList<IDataFeed> Feeds => [];

    /// <summary>
    /// The data a person may upload into it from the admin portal: none unless it says so.
    /// </summary>
    IReadOnlyList<IDataImport> Imports => [];

    /// <summary>
    /// The screens it offers whoever runs it, behind the admin key, as plain data: none unless it says so.
    /// </summary>
    IReadOnlyList<IDataScreen> Screens => [];
}
