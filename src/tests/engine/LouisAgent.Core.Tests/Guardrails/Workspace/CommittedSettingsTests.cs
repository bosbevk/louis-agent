using System.Text.Json;

namespace LouisAgent.Core.Tests.Guardrails.Workspace;

/// <summary>
/// A program's settings files are committed, so the agent's file tools may read them: none holds a value under a
/// secret's key. A secret lives in the user secrets, a git-ignored secrets file or the vault, never here.
/// </summary>
public class CommittedSettingsTests
{
    /// <summary>The folders whose programs are held: the framework, the packs and the demos.</summary>
    private static readonly string[] Roots = ["src", "packs", "demos"];

    /// <summary>A build's copies of the files, which are the same files again.</summary>
    private static readonly string[] Outside = ["/obj/", "/bin/"];

    /// <summary>How a secret's key ends: an API key, an admin key, a token, a client secret, a password, a salt.</summary>
    private static readonly string[] SecretEndings = ["Key", "Token", "Secret", "Password", "Salt"];

    /// <summary>How the files are read: with the comments an appsettings file may hold.</summary>
    private static readonly JsonDocumentOptions Lenient = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>Every committed appsettings file leaves each secret's key empty; the value itself is never shown.</summary>
    [Test]
    public void NoSettingsFile_HoldsASecret()
    {
        var holding =
            from root in Roots
            from file in Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, root), "appsettings*.json",
                SearchOption.AllDirectories)
            let path = Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/')
            where !Outside.Any(path.Contains)
            from key in SecretsHeld(file)
            select $"{path}: {key}";

        Assert.That(string.Join('\n', holding), Is.Empty);
    }

    /// <summary>The keys in one file whose name says secret and whose value isn't empty.</summary>
    private static IEnumerable<string> SecretsHeld(string file)
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(file), Lenient);
        return Leaves(settings.RootElement, "")
            .Where(leaf => leaf.Value.Length > 0 && SecretEndings.Any(ending =>
                leaf.Key.Split(':')[^1].EndsWith(ending, StringComparison.Ordinal)))
            .Select(leaf => leaf.Key)
            .ToList();
    }

    /// <summary>Each text value in the settings, under its key with its sections joined by a colon.</summary>
    private static IEnumerable<(string Key, string Value)> Leaves(JsonElement element, string key) =>
        element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject()
                .SelectMany(property => Leaves(property.Value, Joined(key, property.Name))),
            JsonValueKind.Array => element.EnumerateArray()
                .SelectMany((item, index) => Leaves(item, Joined(key, $"{index}"))),
            JsonValueKind.String => [(key, element.GetString() ?? "")],
            _ => []
        };

    /// <summary>A section's key and its child's name, as configuration writes them.</summary>
    private static string Joined(string key, string name) => key.Length == 0 ? name : $"{key}:{name}";
}
