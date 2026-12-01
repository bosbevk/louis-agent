namespace LouisAgent.Composition.Guardrails.Workspace;

/// <summary>
/// Secret files that neither the agent's file tools nor the web app read or show: <c>.env*</c> and any file ending
/// in <c>.env</c>, such as the <c>secrets.env</c> compose reads, keys and certificates, and credential files. A
/// template (<c>.env.example</c>, <c>.sample</c>, <c>.template</c>) is not one: it documents the settings and is
/// committed, so it holds no secrets.
/// </summary>
public static class SensitiveFiles
{
    /// <summary>The files that are secrets by their whole name.</summary>
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "credentials.json", "secrets.json", "appsettings.development.json",
        "id_rsa", "id_ed25519"
    };

    /// <summary>The endings of a file that holds keys or a certificate, or the settings compose passes.</summary>
    private static readonly string[] SecretEndings = [".pem", ".key", ".pfx", ".env"];

    /// <summary>The endings of a template, which documents the settings and holds no secret.</summary>
    private static readonly string[] TemplateEndings = [".example", ".sample", ".template"];

    /// <summary>Whether the file is a secret, kept from the tools and the web app.</summary>
    public static bool IsSensitive(string path)
    {
        string name = Path.GetFileName(path);
        return IsEnvFile(name) || Names.Contains(name) || EndsWithAny(name, SecretEndings);
    }

    /// <summary>A <c>.env</c> file of any kind, its template aside.</summary>
    private static bool IsEnvFile(string name) =>
        name.StartsWith(".env", StringComparison.OrdinalIgnoreCase) && !EndsWithAny(name, TemplateEndings);

    /// <summary>Whether the name ends with any of these, its case ignored.</summary>
    private static bool EndsWithAny(string name, string[] endings) =>
        endings.Any(ending => name.EndsWith(ending, StringComparison.OrdinalIgnoreCase));
}
