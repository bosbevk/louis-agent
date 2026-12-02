using System.Text.Json;
using LouisAgent.Abstractions.Drafts;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Prompts;
using LouisAgent.Choices;
using LouisAgent.Core.Prompting.Languages;
using LouisAgent.Core.Prompting.Messages;
using LouisAgent.Core.Prompting.Messages.Holes.Fields;
using LouisAgent.Core.Prompting.Messages.Holes.Folders;
using LouisAgent.Core.Prompting.Messages.Holes.Parameters;

namespace LouisAgent.Core.Prompting.Headers.Agent.Reading;

/// <summary>
/// A skill's folder read once with every rule asked: what its files say where they could be read, and every problem
/// found, in the order the files are read, each saying what to change.
/// </summary>
/// <remarks>
/// A Notification: each rule adds its problem and the check goes on, so the agent that wrote the skill hears
/// everything wrong at once, and reading a skill and listing its problems can never disagree. A rule that needs what
/// an earlier one couldn't read, such as the script an unread header would name, is skipped rather than guessed.
/// </remarks>
/// <seealso href="https://martinfowler.com/articles/replaceThrowWithNotification.html">Fowler: replacing throwing exceptions with notification in validations</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0049-nothing-is-compatible-before-a-sale.md">ADR 0049: nothing is backward compatible until something is sold</seealso>
internal sealed class SkillFolderCheck
{
    private readonly List<DraftProblem> _problems = [];
    private readonly string _folder;

    private SkillFolderCheck(string folder)
    {
        _folder = folder;
        Name = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        SkillFile = SkillFileOf();
        Script = SkillFile is not null ? ScriptOf(SkillFile.Header) : null;
        Parameters = ParametersOf();
    }

    /// <summary>The skill's name, its folder's.</summary>
    public string Name { get; }

    /// <summary>The folder's <c>SKILL.md</c>, its header read; none when it couldn't be.</summary>
    public PromptFile? SkillFile { get; }

    /// <summary>The script the header names, and its language; none when it couldn't be found.</summary>
    public (string Path, ScriptLanguage Language)? Script { get; }

    /// <summary>The skill's parameters; none when they couldn't all be read.</summary>
    public SkillParameters? Parameters { get; }

    /// <summary>Every problem found, in the order the files were read.</summary>
    public IReadOnlyList<DraftProblem> Problems => _problems;

    /// <summary>The folder, read and checked.</summary>
    public static SkillFolderCheck Of(string folder) => new(folder);

    /// <summary>The folder's <c>SKILL.md</c>, its header read.</summary>
    private PromptFile? SkillFileOf()
    {
        string path = Path.Combine(_folder, PromptFileName.Skill.Wire());
        if (!File.Exists(path))
        {
            var missing = new SkillFileMissingHoles(_folder);
            Add(SkillErrorMessage.SkillFileMissing, missing, SkillDraftField.SkillFile);
            return null;
        }

        PromptFile file;
        try
        {
            file = PromptHeaders.Split(path, File.ReadAllText(path));
        }
        catch (PromptHeaderException unread)
        {
            var headerUnread = new SkillHeaderUnreadHoles(Name, unread.Message);
            Add(SkillErrorMessage.SkillHeaderUnread, headerUnread, SkillDraftField.SkillFile);
            return null;
        }

        // write-a-skill asks for a plain description: quoted, YAML takes ': ', but a hand edit that drops the quotes
        // breaks the whole header.
        if (file.Header?.Description.Contains(": ", StringComparison.Ordinal) == true)
        {
            var colon = new DescriptionHasColonHoles(Name);
            Add(SkillErrorMessage.DescriptionHasColon, colon, SkillDraftField.SkillFile);
        }

        return file;
    }

    /// <summary>The script the header names, inside the folder, and its language. No header names none.</summary>
    private (string, ScriptLanguage)? ScriptOf(PromptHeader? header)
    {
        if (header?.Script is not { Length: > 0 } named)
        {
            var notNamed = new ScriptNotNamedHoles(Name);
            Add(SkillErrorMessage.ScriptNotNamed, notNamed, SkillDraftField.SkillFile);
            return null;
        }

        if (ScriptInside(_folder, named) is not { } script)
        {
            var outside = new ScriptOutsideFolderHoles(Name, named);
            Add(SkillErrorMessage.ScriptOutsideFolder, outside, SkillDraftField.SkillFile);
            return null;
        }

        if (!File.Exists(script))
        {
            var missing = new ScriptMissingHoles(Name, named);
            Add(SkillErrorMessage.ScriptMissing, missing, SkillDraftField.Script);
            return null;
        }

        if (ScriptExtension.TryLanguageOf(script, out var language)) return (script, language);

        var unknown = new ScriptLanguageUnknownHoles(Name, Path.GetExtension(script), ScriptExtension.Known);
        Add(SkillErrorMessage.ScriptLanguageUnknown, unknown, SkillDraftField.SkillFile, ScriptExtension.All);
        return null;
    }

    /// <summary>
    /// Where the script a header names is, when it is the skill's own file; none for a path that climbs out of the
    /// folder, since the script is run.
    /// </summary>
    internal static string? ScriptInside(string folder, string named)
    {
        string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
        string script = Path.GetFullPath(Path.Combine(folder, named));
        return script.StartsWith(root, StringComparison.Ordinal) ? script : null;
    }

    /// <summary>The folder's parameters: the schema as written, each parameter's type, and the required ones.</summary>
    private SkillParameters? ParametersOf()
    {
        string path = Path.Combine(_folder, SkillFiles.ParametersFile);
        if (!File.Exists(path))
        {
            var missing = new SchemaMissingHoles(Name);
            Add(SkillErrorMessage.SchemaMissing, missing, SkillDraftField.Parameters);
            return null;
        }

        if (SchemaOf(File.ReadAllText(path)) is not { } schema ||
            !schema.TryGetProperty("properties", out var properties) ||
            properties.ValueKind != JsonValueKind.Object)
        {
            var notAnObject = new SchemaNotAnObjectHoles(Name);
            Add(SkillErrorMessage.SchemaNotAnObject, notAnObject, SkillDraftField.Parameters);
            return null;
        }

        // Every parameter is asked, so each one with no type a call can hold is named, not only the first.
        var types = new Dictionary<string, SkillParameterType>();
        var untyped = new List<string>();
        foreach (var parameter in properties.EnumerateObject())
        {
            if (TypeOf(parameter) is { } type) types[parameter.Name] = type;
            else untyped.Add(parameter.Name);
        }

        foreach (string parameter in untyped) AddUntyped(parameter);
        return untyped.Count == 0 ? new SkillParameters(schema, types, RequiredOf(schema)) : null;
    }

    /// <summary>A parameter whose type no call's arguments can hold, with the types that would do.</summary>
    private void AddUntyped(string parameter)
    {
        var typeNames = SettingChoice.Names<SkillParameterType>().ToList();
        var unknown = new ParameterTypeUnknownHoles(Name, parameter, string.Join(", ", typeNames));
        Add(SkillErrorMessage.ParameterTypeUnknown, unknown, SkillDraftField.Parameters, typeNames);
    }

    /// <summary>A problem kept, with the field it is in and the values that would do.</summary>
    private void Add(SkillErrorMessage message, object holes, SkillDraftField field,
        IReadOnlyList<string>? validOptions = null)
    {
        var problem = new DraftProblem(MessageText.Format(message, holes))
        {
            Field = field.Wire(),
            ValidOptions = validOptions
        };
        _problems.Add(problem);
    }

    /// <summary>The file's JSON when it is an object of type object; none when it isn't.</summary>
    private static JsonElement? SchemaOf(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (root.TryGetProperty("type", out var type) &&
                (type.ValueKind != JsonValueKind.String || type.GetString() != "object"))
                return null;

            return root.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>A parameter's type, when it names one a call's arguments can hold.</summary>
    private static SkillParameterType? TypeOf(JsonProperty parameter) =>
        parameter.Value.ValueKind == JsonValueKind.Object &&
        parameter.Value.TryGetProperty("type", out var type) &&
        type.ValueKind == JsonValueKind.String &&
        SettingChoice.TryParse(type.GetString(), out SkillParameterType? known)
            ? known
            : null;

    /// <summary>The parameters a call must give; none when the schema names none.</summary>
    private static IReadOnlyList<string> RequiredOf(JsonElement schema) =>
        schema.TryGetProperty("required", out var required) && required.ValueKind == JsonValueKind.Array
            ? [.. required.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.String).Select(r => r.GetString()!)]
            : [];
}
