using System.Text.Encodings.Web;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;

namespace LouisAgent.Core.Mcp.Tests.Messages;

/// <summary>
/// What our own lines in a server's answer tell the model is pinned: every text rendered with its holes named, compared
/// with a committed file. To change one: LOUIS_UPDATE_GOLDEN=1, run, read the diff, commit.
/// </summary>
public class McpServersToolMessageSnapshotTests
{
    /// <summary>The golden file the texts are held to.</summary>
    private static readonly string GoldenFile = Path.Combine(TestPaths.RepoRoot,
        "src/tests/engine/LouisAgent.Core.Mcp.Tests", "Messages", "McpServersToolMessageSnapshot.json");

    /// <summary>One entry a line, its letters as they are.</summary>
    private static readonly JsonSerializerOptions Readable = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The texts are the committed ones, or the run writes them when asked to.</summary>
    [Test]
    public void WhatTheModelIsTold_MatchesTheGoldenFile()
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
            A text the model reads in a server's answer changed. If that is intended, rerun with LOUIS_UPDATE_GOLDEN=1 and review the diff.
            """);
    }

    /// <summary>Every member's text, its holes shown as names.</summary>
    private static string Snapshot()
    {
        var rendered = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var message in Enum.GetValues<McpServersToolMessage>())
        {
            string text = MessageText.Template(message);
            foreach (string hole in MessageText.Holes(text)) text = text.Replace($"{{{hole}}}", $"<{hole}>");
            rendered.Add(message.ToString(), text.ReplaceLineEndings("\n"));
        }

        return $"{JsonSerializer.Serialize(rendered, Readable).ReplaceLineEndings("\n")}\n";
    }
}
