using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LouisAgent.Testing.Settings;

/// <summary>
/// Whether a blank in a program's appsettings.json means none: the settings bound from the committed file, against
/// those bound from the same file with every blank value taken out, section by section.
/// </summary>
public static class BlankSettings
{
    /// <summary>How a section's settings are written to compare them: every value, cycles left out.</summary>
    private static readonly JsonSerializerOptions Compared = new()
    {
        ReferenceHandler = ReferenceHandler.IgnoreCycles,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    /// Each section whose settings a blank in the file changes, with what it binds to with the blanks and without;
    /// empty when every blank reads as none.
    /// </summary>
    public static IReadOnlyList<string> Differences(Func<IHostApplicationBuilder> newBuilder,
        Action<LouisAgentBuilder> compose, string file)
    {
        var reading = new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };
        var withBlanks = Bound(newBuilder(), compose, Keys(JsonNode.Parse(File.ReadAllText(file), null, reading)!));
        var trimmed = JsonNode.Parse(File.ReadAllText(file), null, reading)!;
        DropBlanks(trimmed);
        var withoutBlanks = Bound(newBuilder(), compose, Keys(trimmed));

        return
        [
            .. withBlanks.Where(section => withoutBlanks[section.Key] != section.Value)
                .Select(section => Described(section.Key, section.Value, withoutBlanks[section.Key]))
        ];
    }

    /// <summary>One section that a blank changes, as a failing test shows it.</summary>
    private static string Described(string section, string withBlanks, string withoutBlanks) =>
        $"{section}:\n  with blanks    {withBlanks}\n  without blanks {withoutBlanks}";

    /// <summary>Every section the composition binds, as its finished settings read, over these keys.</summary>
    private static Dictionary<string, string> Bound(IHostApplicationBuilder builder, Action<LouisAgentBuilder> compose,
        IEnumerable<KeyValuePair<string, string?>> keys)
    {
        var sections = ComposedSections.Of(builder, compose);
        builder.Configuration.AddInMemoryCollection(keys);
        using var services = builder.Services.BuildServiceProvider();
        return sections.DistinctBy(bound => bound.Section)
            .ToDictionary(bound => bound.Section, bound => Read(services, bound));
    }

    /// <summary>A section's finished settings as JSON, or the reason they can't be had.</summary>
    private static string Read(IServiceProvider services, BoundSection bound)
    {
        try
        {
            object options = services.GetRequiredService(typeof(IOptions<>).MakeGenericType(bound.Options));
            object? value = options.GetType().GetProperty(nameof(IOptions<object>.Value))!.GetValue(options);
            return JsonSerializer.Serialize(value, bound.Options, Compared);
        }
        catch (Exception failed)
        {
            return $"refused: {(failed.InnerException ?? failed).Message}";
        }
    }

    /// <summary>
    /// The file's settings as configuration keys, laid out as .NET's JSON reader lays them: a section's keys joined
    /// by a colon, an array's items by their place, a text as itself and any other value as its JSON.
    /// </summary>
    private static IEnumerable<KeyValuePair<string, string?>> Keys(JsonNode node, string prefix = "")
    {
        IEnumerable<(string Key, JsonNode? Value)> children = node switch
        {
            JsonObject settings => settings.Select(child => (child.Key, child.Value)),
            JsonArray items => items.Select((item, place) => (place.ToString(CultureInfo.InvariantCulture), item)),
            _ => []
        };
        foreach (var (key, value) in children)
        {
            string path = prefix.Length == 0 ? key : $"{prefix}:{key}";
            if (value is JsonObject or JsonArray)
            {
                foreach (var nested in Keys(value, path)) yield return nested;
                continue;
            }

            string? text = value is JsonValue leaf && leaf.TryGetValue(out string? words)
                ? words
                : value?.ToJsonString();
            yield return new KeyValuePair<string, string?>(path, text);
        }
    }

    /// <summary>Takes out every empty text under this node.</summary>
    private static void DropBlanks(JsonNode node)
    {
        if (node is not JsonObject settings) return;
        foreach (var (key, value) in settings.ToList())
        {
            if (value is JsonValue text && text.TryGetValue(out string? words) && words.Length == 0)
                settings.Remove(key);
            else if (value is not null) DropBlanks(value);
        }
    }
}
