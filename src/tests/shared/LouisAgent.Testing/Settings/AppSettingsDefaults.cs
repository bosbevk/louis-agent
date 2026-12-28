using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Settings;

namespace LouisAgent.Testing.Settings;

/// <summary>
/// A program's <c>appsettings.json</c> as its options write it: every section its builder bound, every setting at its
/// default, a text left unset, a secret among them, written empty. A map of settings objects, the model profiles or
/// the products, keeps the committed file's entries and values, each with every key its record has. The file is a
/// golden.
/// </summary>
public static class AppSettingsDefaults
{
    /// <summary>
    /// The settings whose value the file chooses rather than a default: the profile the host runs, and the profile and
    /// model its evals are judged on, among the profiles it lists.
    /// </summary>
    private static readonly HashSet<string> ChosenInTheFile =
        ["Llm:Profile", "Evals:JudgeProfile", "Evals:JudgeModel", "Evals:JudgeThinking"];

    /// <summary>The file's layout: indented by two, as the .NET templates write it.</summary>
    private static readonly JsonSerializerOptions Layout = new()
    {
        WriteIndented = true,
        IndentSize = 2
    };

    /// <summary>How the committed file is read: comments allowed, as the configuration's reader allows them.</summary>
    private static readonly JsonDocumentOptions Reading = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>The program's appsettings.json for these sections, keeping what the committed file chooses.</summary>
    public static string Render(IEnumerable<BoundSection> sections, JsonObject? kept = null)
    {
        var file = new JsonObject();
        foreach (var bound in Sections.DropRepeats(sections))
        {
            var holder = SectionIn(file, bound.Section);
            foreach (var (key, value) in SectionSettings(bound, At(kept, bound.Section)))
                holder[key] = value;
        }

        return $"{file.ToJsonString(Layout).ReplaceLineEndings("\n")}\n";
    }

    /// <summary>
    /// The file at this path, against what the sections render from it. With <c>LOUIS_UPDATE_GOLDEN=1</c> the file is
    /// replaced by what they render, so its diff is the review.
    /// </summary>
    public static (string Kept, string Rendered) Golden(string path, IEnumerable<BoundSection> sections)
    {
        string kept = File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : "";
        string rendered = Render(sections, Parse(kept));
        if (Environment.GetEnvironmentVariable("LOUIS_UPDATE_GOLDEN") != "1") return (kept, rendered);

        File.WriteAllText(path, rendered);
        return (rendered, rendered);
    }

    /// <summary>
    /// Whether the file's <c>Llm:Profile</c> is one of its listed profiles, or empty where it lists none, so a host
    /// never runs a profile it doesn't have.
    /// </summary>
    public static bool RunsAListedProfile(string file)
    {
        var llm = At(Parse(file), "Llm");
        string chosen = Find(llm, "Profile")?.GetValue<string>() ?? "";
        var listed = (Find(llm, "Profiles") as JsonObject)?.Select(entry => entry.Key).ToList() ?? [];
        return listed.Count == 0 ? chosen.Length == 0 : listed.Contains(chosen, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The names of the file's <c>Llm:Profiles</c> that set no alias.</summary>
    public static IReadOnlyList<string> ProfilesWithoutAnAlias(string file)
    {
        var profiles = Find(At(Parse(file), "Llm"), "Profiles") as JsonObject;
        return profiles?.Where(entry => string.IsNullOrWhiteSpace(
                Find(entry.Value as JsonObject, "Alias")?.GetValue<string>()))
            .Select(entry => entry.Key).ToList() ?? [];
    }

    /// <summary>The provider each of the file's <c>Llm:Profiles</c> names, to ask whether the host has it.</summary>
    public static IReadOnlyList<string> ListedProviders(string file)
    {
        var profiles = Find(At(Parse(file), "Llm"), "Profiles") as JsonObject;
        return profiles?.Select(entry => Find(entry.Value as JsonObject, "Provider")?.GetValue<string>() ?? "")
            .ToList() ?? [];
    }

    /// <summary>The committed file's settings, or none when there is no file yet.</summary>
    private static JsonObject? Parse(string file) =>
        file.Length == 0 ? null : JsonNode.Parse(file, documentOptions: Reading) as JsonObject;

    /// <summary>The object a section's path names, made where missing: <c>Api:Limits</c> under <c>Api</c>.</summary>
    private static JsonObject SectionIn(JsonObject file, string section)
    {
        var holder = file;
        foreach (string part in section.Split(':'))
        {
            if (holder[part] is not JsonObject next)
            {
                next = new JsonObject();
                holder[part] = next;
            }

            holder = next;
        }

        return holder;
    }

    /// <summary>The committed object at a section's path, or none.</summary>
    private static JsonObject? At(JsonObject? file, string section) =>
        section.Split(':').Aggregate(file, (holder, part) => Find(holder, part) as JsonObject);

    /// <summary>A key's node in an object, its case ignored as the configuration ignores it.</summary>
    private static JsonNode? Find(JsonObject? holder, string key) =>
        holder?.FirstOrDefault(entry => string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>
    /// One section's keys: the entries the file holds, for a section that is itself a map, such as the products; else
    /// its type's settings.
    /// </summary>
    private static IEnumerable<(string Key, JsonNode? Value)> SectionSettings(BoundSection bound, JsonObject? kept) =>
        EntryType(bound.Options) is { } entry
            ? Entries(kept, entry, bound.Section).Select(pair => (pair.Key, pair.Value?.DeepClone()))
            : Settings(Activator.CreateInstance(bound.Options)!, kept, bound.Section, keepValues: false);

    /// <summary>
    /// Each setting an options object binds, in the order its type declares it: kept from the file where the file
    /// chooses it, or where the object is an entry of a map the file holds; else at its value.
    /// </summary>
    private static IEnumerable<(string Key, JsonNode? Value)> Settings(object options, JsonObject? kept, string path,
        bool keepValues) =>
        from property in Properties(options.GetType())
        let at = $"{path}:{property.Name}"
        let fromFile = Find(kept, property.Name)
        select (property.Name, Setting(property, property.GetValue(options), fromFile, at, keepValues));

    /// <summary>One setting: the file's value, a map's entries from the file, or the value as written.</summary>
    private static JsonNode? Setting(PropertyInfo property, object? value, JsonNode? fromFile, string at,
        bool keepValues) => property.PropertyType switch
        {
            _ when fromFile is JsonValue chosen && (keepValues || ChosenInTheFile.Contains(at)) => chosen.DeepClone(),
            _ when fromFile is JsonArray listed && keepValues => listed.DeepClone(),
            var type when EntryType(type) is { } entry => Entries(fromFile as JsonObject, entry, at),
            var type when value is not null && IsOptionsObject(type) => Nested(value, fromFile as JsonObject, at,
                keepValues),
            var type => Value(type, value)
        };

    /// <summary>
    /// A map's entries as the file holds them, each written with every key its record has, the file's values kept and
    /// the rest at their defaults; a key its record doesn't have fails, naming the entry and the key.
    /// </summary>
    private static JsonObject Entries(JsonObject? fromFile, Type entry, string at)
    {
        var entries = new JsonObject();
        foreach (var (name, node) in fromFile ?? [])
        {
            var known = Properties(entry).Select(property => property.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string? unknown = (node as JsonObject)?.Select(key => key.Key).FirstOrDefault(key => !known.Contains(key));
            if (unknown is not null)
                throw new InvalidOperationException(
                    $"{at}:{name} names {unknown}, which {entry.Name} has no setting for.");
            entries[name] = Nested(Activator.CreateInstance(entry)!, node as JsonObject, $"{at}:{name}",
                keepValues: true);
        }

        return entries;
    }

    /// <summary>An options object inside another, as its own settings.</summary>
    private static JsonObject Nested(object value, JsonObject? fromFile, string at, bool keepValues)
    {
        var nested = new JsonObject();
        foreach (var (key, setting) in Settings(value, fromFile, at, keepValues)) nested[key] = setting;
        return nested;
    }

    /// <summary>The settable properties a settings type binds, in the order it declares them.</summary>
    private static IEnumerable<PropertyInfo> Properties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetIndexParameters().Length == 0 && property.SetMethod is { IsPublic: true });

    /// <summary>The settings type a map's values are, when the map holds settings objects keyed by name.</summary>
    private static Type? EntryType(Type type) =>
        type.IsGenericType && type.GetGenericArguments() is [var key, var entry] && key == typeof(string) &&
        typeof(IDictionary).IsAssignableFrom(type) && IsOptionsObject(entry)
            ? entry
            : null;

    /// <summary>A class of settings the binder fills: a parameterless constructor, not text or an address.</summary>
    private static bool IsOptionsObject(Type type) =>
        type.IsClass && type != typeof(string) && type != typeof(Uri) &&
        type.GetConstructor(Type.EmptyTypes) is not null;

    /// <summary>A plain setting's value as the file writes it, a value left unset as empty text.</summary>
    private static JsonNode? Value(Type type, object? value) => value switch
    {
        null when IsOptionsObject(type) => Nested(Activator.CreateInstance(type)!, null, "", keepValues: false),
        null => JsonValue.Create(""),
        string text => JsonValue.Create(text),
        bool flag => JsonValue.Create(flag),
        Enum choice => JsonValue.Create(Wire(choice)),
        TimeSpan time => JsonValue.Create(time.ToString("c", CultureInfo.InvariantCulture)),
        Uri address => JsonValue.Create(address.ToString()),
        IConvertible number when value.GetType().IsPrimitive || value is decimal => JsonValue.Create(
            Convert.ToDecimal(number, CultureInfo.InvariantCulture)),
        IDictionary map => new JsonObject(map.Cast<DictionaryEntry>().Select(entry => KeyValuePair.Create(
            Convert.ToString(entry.Key, CultureInfo.InvariantCulture)!,
            Value(entry.Value?.GetType() ?? typeof(string), entry.Value)))),
        IEnumerable list => new JsonArray([
            .. list.Cast<object?>().Select(item => Value(item?.GetType() ?? typeof(string), item))
        ]),
        _ => Nested(value, null, "", keepValues: false)
    };

    /// <summary>
    /// A choice by its wire name, the text a host's setting names it with: <c>.Wire()</c> made for the choice's own
    /// type, which is known only as the file is written.
    /// </summary>
    private static string Wire(Enum choice) =>
        (string)typeof(WireExtensions).GetMethod(nameof(WireExtensions.Wire))!.MakeGenericMethod(choice.GetType())
            .Invoke(null, [choice])!;
}
