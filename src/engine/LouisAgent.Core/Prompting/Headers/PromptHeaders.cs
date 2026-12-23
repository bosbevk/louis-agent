using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Prompting.Headers.Yaml;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Fields;
using LouisAgent.Core.Prompting.Messages.Holes.Pairs;
using LouisAgent.Core.Prompting.Messages.Holes.Reading;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace LouisAgent.Core.Prompting.Headers;

/// <summary>
/// Reads a prompt's front matter: a YAML block between two <c>---</c> lines at the top of the file, with the
/// Agent Skills spec's <c>name</c> and <c>description</c> and ours under <c>metadata</c> (<c>level</c>,
/// <c>toolsets</c>, <c>load</c>, a skill's <c>script</c>, and an agent's <c>model</c> and <c>effort</c>), and gives it
/// apart from the body the model reads:
/// <code>
/// ---
/// name: acme-helper
/// description: Acme's helper. What it does, and when it is loaded.
/// metadata:
///   level: subagent
///   toolsets: files?
/// ---
/// </code>
/// A file that doesn't open with the fence has no header and is read whole.
/// </summary>
/// <remarks>
/// A strict reader (ADR 0049, no lenient reader): the YAML is read as YamlDotNet's node model, every key checked
/// against the few it takes, so a misspelled <c>toolset</c> refuses the file instead of quietly loading nothing, and
/// an anchor or an alias refuses it too. Each refusal names the file.
/// The metadata values are text, as the spec's map of strings is; the toolsets a comma list.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0049-nothing-is-compatible-before-a-sale.md">ADR 0049: nothing is backward compatible until something is sold</seealso>
public static class PromptHeaders
{
    /// <summary>The longest description the spec takes.</summary>
    public const int MaxDescription = 1024;

    private const string Fence = "---";

    private static readonly string[] Keys = ["name", "description", "metadata"],
        MetadataKeys = ["level", "toolsets", "load", "script", "loaded", "model", "effort"];

    /// <summary>The file's header, when it has one, and its body.</summary>
    public static PromptFile Split(string path, string text)
    {
        string newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string open = Fence + newline, close = newline + Fence + newline;
        if (!text.StartsWith(open, StringComparison.Ordinal)) return new PromptFile(path, null, text);

        int end = text.IndexOf(close, open.Length - newline.Length, StringComparison.Ordinal);
        if (end < 0)
        {
            var unclosed = new NotClosedHoles(path);
            throw Refuse(PromptHeaderMessage.NotClosed, unclosed);
        }

        string yaml = end < open.Length ? "" : text[open.Length..end];
        return new PromptFile(path, Read(path, yaml), text[(end + close.Length)..]);
    }

    /// <summary>The header in the YAML, every key checked.</summary>
    private static PromptHeader Read(string path, string yaml)
    {
        var root = RootOf(path, yaml);
        CheckKeys(path, root, Keys);
        string expected = NameFor(path);
        string? name = ReadText(path, root, "name");
        if (name != expected)
        {
            var misnamed = new NameNotTheFilesHoles(path, name ?? "", expected);
            throw Refuse(PromptHeaderMessage.NameNotTheFiles, misnamed);
        }

        if (ReadText(path, root, "description") is not { Length: > 0 and <= MaxDescription } description)
        {
            var undescribed = new DescriptionMissingHoles(path, MaxDescription);
            throw Refuse(PromptHeaderMessage.DescriptionMissing, undescribed);
        }

        var metadata = FindChild(root, "metadata") as YamlMappingNode;
        if (metadata is not null) CheckKeys(path, metadata, MetadataKeys);
        string? script = metadata is null ? null : ReadText(path, metadata, "script");
        var level = LevelOf(path, metadata);
        return new PromptHeader(name, description, level, ToolsetsOf(path, metadata), LoadOf(path, metadata), script)
        {
            Loaded = ListOf(path, metadata, "loaded"),
            Pair = PairOf(path, metadata, level)
        };
    }

    /// <summary>
    /// The model and effort an ask runs the agent on when it names none; none when the header names neither. A lookup
    /// agent runs on its host's models, so its file names none.
    /// </summary>
    private static ModelPair? PairOf(string path, YamlMappingNode? metadata, RoleLevel? level)
    {
        string? model = metadata is null ? null : ReadText(path, metadata, "model");
        string? effort = metadata is null ? null : ReadText(path, metadata, "effort");
        bool modelNamed = !string.IsNullOrWhiteSpace(model), effortNamed = !string.IsNullOrWhiteSpace(effort);
        if (!modelNamed && !effortNamed) return null;
        if (level == RoleLevel.Lookup)
        {
            var onALookup = new PairOnALookupHoles(path);
            throw Refuse(PromptHeaderMessage.PairOnALookup, onALookup);
        }

        if (modelNamed != effortNamed)
        {
            var half = new PairHalfNamedHoles(path);
            throw Refuse(PromptHeaderMessage.PairHalfNamed, half);
        }

        if (ModelPair.TryParse(model, effort, out var pair)) return pair;

        var noEffort = new PairEffortUnknownHoles(path, effort!.Trim(), ModelPair.Efforts);
        throw Refuse(PromptHeaderMessage.PairEffortUnknown, noEffort);
    }

    /// <summary>
    /// The name a prompt's header must give: a skill's folder's for its <c>SKILL.md</c>, the shape Claude Code's skills
    /// have, every other prompt's own file's, and a model's file beside a base its base's.
    /// </summary>
    private static string NameFor(string path)
    {
        string named = SkillFiles.BaseOf(path);
        return Path.GetFileName(named) == PromptFileName.Skill.Wire()
            ? Path.GetFileName(Path.GetDirectoryName(named))!
            : Path.GetFileNameWithoutExtension(named);
    }

    /// <summary>The YAML's top mapping; an empty header is an empty one.</summary>
    private static YamlMappingNode RootOf(string path, string yaml)
    {
        // The refusal is made before the read, so a fault in making it is never taken for the header's.
        var marked = new AnchorOrAliasUsedHoles(path);
        var refusal = Refuse(PromptHeaderMessage.AnchorOrAliasUsed, marked);
        var parser = new AnchorlessParser(new Parser(new StringReader(yaml)), refusal);

        var stream = new YamlStream();
        try
        {
            stream.Load(parser);
        }
        // Two of the YAML reader's errors aren't YamlExceptions: lists or mappings nested too deep, and a tag or a
        // character that can't exist. Each is the header's fault too, so each refuses the file.
        catch (Exception ex) when (ex is YamlException or InvalidOperationException or ArgumentException)
        {
            var unread = new NotYamlHoles(path, ex.Message);
            throw Refuse(PromptHeaderMessage.NotYaml, unread);
        }

        return stream.Documents.FirstOrDefault()?.RootNode as YamlMappingNode ?? new YamlMappingNode();
    }

    /// <summary>Refuses a key that isn't plain text, or one the mapping may not have.</summary>
    private static void CheckKeys(string path, YamlMappingNode mapping, string[] keys)
    {
        if (mapping.Children.Keys.Any(k => k is not YamlScalarNode))
        {
            var notText = new KeyNotTextHoles(path);
            throw Refuse(PromptHeaderMessage.KeyNotText, notText);
        }

        var key = mapping.Children.Keys.OfType<YamlScalarNode>().FirstOrDefault(k => !keys.Contains(k.Value));
        if (key is null) return;

        var unknown = new KeyUnknownHoles(path, key.Value ?? "");
        throw Refuse(PromptHeaderMessage.KeyUnknown, unknown);
    }

    /// <summary>The level a role or mode runs at, by its wire name; none for a guide.</summary>
    private static RoleLevel? LevelOf(string path, YamlMappingNode? metadata)
    {
        if (metadata is null || ReadText(path, metadata, "level") is not { } level) return null;
        if (SettingChoice.TryParse(level, out RoleLevel? parsed)) return parsed;

        var unknown = new LevelUnknownHoles(path, level, string.Join(", ", SettingChoice.Names<RoleLevel>()));
        throw Refuse(PromptHeaderMessage.LevelUnknown, unknown);
    }

    /// <summary>How a skill loads, by its wire name; none for a prompt that isn't a skill.</summary>
    private static SkillLoad? LoadOf(string path, YamlMappingNode? metadata)
    {
        if (metadata is null || ReadText(path, metadata, "load") is not { } load) return null;
        if (SettingChoice.TryParse(load, out SkillLoad? parsed)) return parsed;

        var unknown = new LoadUnknownHoles(path, load, string.Join(", ", SettingChoice.Names<SkillLoad>()));
        throw Refuse(PromptHeaderMessage.LoadUnknown, unknown);
    }

    /// <summary>The toolsets the prompt always loads, a comma list; none when it names none.</summary>
    private static IReadOnlyList<string> ToolsetsOf(string path, YamlMappingNode? metadata) =>
        ListOf(path, metadata, "toolsets");

    /// <summary>A metadata key's comma list, each name trimmed; none when the key isn't there.</summary>
    private static IReadOnlyList<string> ListOf(string path, YamlMappingNode? metadata, string key) =>
        metadata is not null && ReadText(path, metadata, key) is { } list
            ? list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];

    /// <summary>A key's text, or none when the mapping lacks it; a list or a mapping there refuses.</summary>
    private static string? ReadText(string path, YamlMappingNode mapping, string key)
    {
        var node = FindChild(mapping, key);
        if (node is null) return null;
        if (node is YamlScalarNode scalar) return scalar.Value;

        var notText = new ValueNotTextHoles(path, key);
        throw Refuse(PromptHeaderMessage.ValueNotText, notText);
    }

    /// <summary>A key's node, or none.</summary>
    private static YamlNode? FindChild(YamlMappingNode mapping, string key) =>
        mapping.Children.TryGetValue(new YamlScalarNode(key), out var node) ? node : null;

    /// <summary>The refusal the person reads.</summary>
    private static PromptHeaderException Refuse(PromptHeaderMessage message, object values) =>
        new(MessageText.Format(message, values));
}
