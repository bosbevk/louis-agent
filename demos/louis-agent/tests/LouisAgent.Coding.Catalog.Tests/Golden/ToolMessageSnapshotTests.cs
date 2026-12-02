using LouisAgent.Core.Config;
using System.Text.Encodings.Web;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Web.Abstractions.Messages;

namespace LouisAgent.Coding.Tests.Golden;

/// <summary>
/// The texts tools return to the model (errors, timeouts, what to do instead) are part of what the model reads, like
/// the tool descriptions in ModelRequestSnapshotTests. Every *ToolMessage enum, the shared one and each area's, is rendered
/// with a fixed sample per hole ({Path} becomes &lt;Path&gt;), keyed by the member's bare name, and compared with a
/// committed golden file, so a wording change is deliberate and reviewed. Member names are unique across them (a test
/// below holds that), so the keys don't depend on which enum a text lives in.
/// </summary>
/// <remarks>To change one: set LOUIS_UPDATE_GOLDEN=1, run this test, review the file's diff, commit it.</remarks>
public class ToolMessageSnapshotTests
{
    /// <summary>The golden file the texts are held to.</summary>
    private static readonly string GoldenFile = Path.Combine(TestPaths.RepoRoot,
        "demos/louis-agent/tests/LouisAgent.Coding.Catalog.Tests/Golden", "ToolMessageSnapshot.json");

    /// <summary>Every *ToolMessage enum: core's, the shared one, and each of the demo's packs'.</summary>
    private static readonly Type[] ToolMessages = new[]
        {
            typeof(AgentOptions).Assembly, typeof(ToolMessage).Assembly, typeof(WebToolMessage).Assembly
        }
        .Concat(CodingPrompts.Catalog.Packs.Select(pack => pack.GetType().Assembly)).Distinct()
        .SelectMany(assembly => assembly.GetTypes())
        .Where(t => t.IsEnum && t.Name.EndsWith("ToolMessage", StringComparison.Ordinal) &&
                    t.Namespace?.Split('.').Last() == "Messages")
        .ToArray();

    /// <summary>Every text with a sample per hole, keyed by its member's name, as the golden file holds them.</summary>
    private static string Snapshot()
    {
        var rendered = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (Enum message in ToolMessages.SelectMany(t => Enum.GetValues(t).Cast<Enum>()))
        {
            string text = MessageText.Template(message);
            foreach (string hole in MessageText.Holes(text)) text = text.Replace($"{{{hole}}}", $"<{hole}>");
            // Add, not the indexer: a name in two enums would overwrite the other's text without a sound.
            rendered.Add(message.ToString(), text.ReplaceLineEndings("\n"));
        }

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        return $"{JsonSerializer.Serialize(rendered, options).ReplaceLineEndings("\n")}\n";
    }

    /// <summary>No two *ToolMessage enums share a member's name, since the file keys each text by it.</summary>
    [Test]
    public void NoTwoToolMessageEnums_ShareAMemberName()
    {
        // The golden file keys each text by its member's name, so two enums with one name would share one text.
        var owners = ToolMessages
            .SelectMany(t => Enum.GetNames(t).Select(name => (Name: name, Enum: t.Name)))
            .GroupBy(m => m.Name)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(m => m.Enum))}")
            .ToList();

        Assert.That(owners, Is.Empty,
            $"These member names appear in more than one *ToolMessage enum:\n  {string.Join("\n  ", owners)}");
    }

    /// <summary>What the tools tell the model matches the golden file, or it is written again on purpose.</summary>
    [Test]
    public void WhatToolsTellTheModel_MatchesTheGoldenFile()
    {
        string actual = Snapshot();
        if (Environment.GetEnvironmentVariable("LOUIS_UPDATE_GOLDEN") == "1")
        {
            File.WriteAllText(GoldenFile, actual);
            Assert.Pass($"Wrote {GoldenFile}; review its diff before committing.");
        }

        Assert.That(File.Exists(GoldenFile), $"No golden file; run with LOUIS_UPDATE_GOLDEN=1 to write {GoldenFile}.");
        Assert.That(actual, Is.EqualTo(File.ReadAllText(GoldenFile).ReplaceLineEndings("\n")),
            """
            A text tools return to the model changed. If that is intended, rerun with LOUIS_UPDATE_GOLDEN=1 and review the diff.
            """);
    }
}
