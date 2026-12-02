using System.Text.Json;

namespace LouisAgent.Core.Tests.Guardrails.Workspace;

/// <summary>
/// A program's settings files are committed, so the agent's file tools may read them: none holds a value under a
/// secret's key, or a connection string with its password. A secret lives in the user secrets, a git-ignored secrets
/// file or the vault, never here.
/// </summary>
public class CommittedSettingsTests
{
    /// <summary>The folders whose programs are held: the framework, the packs and the demos.</summary>
    private static readonly string[] Roots = ["src", "packs", "demos"];

    /// <summary>A build's copies of the files, which are the same files again.</summary>
    private static readonly string[] BuildOutput = ["/obj/", "/bin/"];

    /// <summary>
    /// How a secret's key ends: an API key, an admin key, a token, a client secret, a password, a salt, the accounts'
    /// database connection.
    /// </summary>
    private static readonly string[] SecretEndings = ["Key", "Token", "Secret", "Password", "Salt", "SqlUrl"];

    /// <summary>What a connection string holds its password under.</summary>
    private static readonly string[] PasswordParts = ["Password=", "Pwd="];

    /// <summary>How the files are read: with the comments an appsettings file may hold.</summary>
    private static readonly JsonDocumentOptions Lenient = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>Every committed appsettings file leaves each secret empty; the value itself is never shown.</summary>
    [Test]
    public void NoSettingsFile_HoldsASecret()
    {
        var holding =
            from root in Roots
            from file in Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, root), "appsettings*.json",
                SearchOption.AllDirectories)
            let path = Path.GetRelativePath(TestPaths.RepoRoot, file).Replace('\\', '/')
            where !BuildOutput.Any(path.Contains)
            from key in SecretsHeld(file)
            select $"{path}: {key}";

        Assert.That(string.Join('\n', holding), Is.Empty);
    }

    /// <summary>The keys in one file holding a secret: a key whose name says so, or a value that carries one.</summary>
    private static IEnumerable<string> SecretsHeld(string file)
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(file), Lenient);
        return Leaves(settings.RootElement, "")
            .Where(leaf => leaf.Value.Length > 0 && (NamesASecret(leaf.Key) || HoldsCredential(leaf.Value)))
            .Select(leaf => leaf.Key)
            .ToList();
    }

    /// <summary>Whether the key's last word says it is a secret.</summary>
    private static bool NamesASecret(string key) =>
        SecretEndings.Any(ending => key.Split(':')[^1].EndsWith(ending, StringComparison.Ordinal));

    /// <summary>
    /// Whether the value carries a credential whatever its key: an address with a user in it, or a connection string
    /// with its password. An address with none, as a container's database has, is no secret.
    /// </summary>
    private static bool HoldsCredential(string value) =>
        (Uri.TryCreate(value, UriKind.Absolute, out var address) && address.UserInfo.Length > 0) ||
        PasswordParts.Any(part => value.Contains(part, StringComparison.OrdinalIgnoreCase));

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
