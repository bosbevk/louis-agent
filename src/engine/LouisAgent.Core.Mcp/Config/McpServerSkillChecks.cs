using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Servers;
using LouisAgent.Core.Prompting;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Mcp.Config;

/// <summary>
/// Stops the start of a host whose server names a guide that isn't there, naming each such server's key at once. It
/// looks among the prompts of the product's catalogue and core's own files.
/// </summary>
/// <remarks>
/// Microsoft's options pattern, a second check beside <see cref="McpServersChecks"/>: it needs the catalogue, which
/// exists only once the host is built, so it can't run while the settings are read as the host is composed. It never
/// reads core's prompt list, since asking for that fixes the prompts, and a console host starts its services before
/// the product's own are registered.
/// </remarks>
/// <param name="catalog">What the product's prompts are held in.</param>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0018-built-in-prompts-embedded.md">ADR 0018: built-in prompts are embedded</seealso>
internal sealed class McpServerSkillChecks(AgentCatalog catalog) : IValidateOptions<McpServersOptions>
{
    /// <summary>The refusal of each server whose guide no prompt holds, none when every guide is there.</summary>
    public ValidateOptionsResult Validate(string? name, McpServersOptions options)
    {
        List<string> failures =
        [
            .. options.Servers
                .Where(server => server.Value.Skill is { } skill && !IsThere(PackToolset.SkillFile(skill)))
                .Select(server => Refused(server.Key, server.Value.Skill!))
        ];
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>Whether core's files or one of the product's prompts hold this file.</summary>
    private bool IsThere(string file) =>
        SkillFileSource.CoreFiles.Contains(file) || catalog.Prompts.Any(prompts => prompts.GetFileInfo(file).Exists);

    /// <summary>The refusal of one server's guide, naming its key.</summary>
    private static string Refused(string server, string skill)
    {
        string key = McpServersOptions.KeyOf(server, nameof(McpServerOptions.Skill));
        var notFound = new SkillNotFoundHoles(key, skill, PackToolset.SkillFile(skill));
        return MessageText.Format(McpServersErrorMessage.SkillNotFound, notFound);
    }
}
