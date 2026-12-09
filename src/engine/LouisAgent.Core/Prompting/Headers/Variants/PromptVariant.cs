using System.Text;

namespace LouisAgent.Core.Prompting.Headers.Variants;

/// <summary>
/// The keys a model's name gives the files written for it beside a prompt, <c>voice.qwen3.5-4b.md</c> or
/// <c>SKILL.qwen3.5.md</c>: its exact name, then its family, before the base file itself. A model no file is named for
/// reads the base, so its prompt never changes.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0114-an-identitys-skills-load-always-or-on-demand.md">ADR 0114: an identity's skills load always or on demand</seealso>
/// <param name="Exact">The whole name as a file name holds it: <c>qwen3.5-4b</c>.</param>
/// <param name="Family">The name before its tag: <c>qwen3.5</c>.</param>
public sealed record PromptVariant(string Exact, string Family)
{
    private const string Markdown = ".md";
    private const char Tag = ':', Folder = '/', Gap = '-';

    /// <summary>The keys of this model, or none when no model is named.</summary>
    public static PromptVariant? For(string? model)
    {
        if (string.IsNullOrWhiteSpace(model)) return null;

        // Only the model's own name counts, not where it was pulled from (hf.co/someone/...).
        string name = model.ToLowerInvariant();
        name = name[(name.LastIndexOf(Folder) + 1)..];
        int tag = name.IndexOf(Tag);
        return new PromptVariant(KeyOf(name), KeyOf(tag < 0 ? name : name[..tag]));
    }

    /// <summary>The file this model reads for a prompt: the exact model's, else the family's, else the base.</summary>
    public string PathOf(string basePath)
    {
        string stem = basePath[..^Markdown.Length];
        return new[] { Exact, Family }
            .Select(key => $"{stem}.{key}{Markdown}")
            .FirstOrDefault(path => PromptCatalog.Get(path) is not null) ?? basePath;
    }

    /// <summary>The variants among these paths that have no base beside them.</summary>
    public static IReadOnlyList<string> Orphans(IEnumerable<string> paths)
    {
        var all = paths.ToHashSet(StringComparer.Ordinal);
        return all.Where(path => SkillFiles.IsVariant(path) && !all.Contains(SkillFiles.BaseOf(path)))
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// A name as a file name holds it on every system: a character it can't is a dash, never two in a row.
    /// </summary>
    private static string KeyOf(string name)
    {
        var key = new StringBuilder(name.Length);
        foreach (char c in name)
        {
            char kept = IsKept(c) ? c : Gap;
            if (kept == Gap && key.Length > 0 && key[^1] == Gap) continue;

            key.Append(kept);
        }

        return key.ToString();
    }

    /// <summary>A character a file name keeps as it is.</summary>
    private static bool IsKept(char c) => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_' or Gap;
}
