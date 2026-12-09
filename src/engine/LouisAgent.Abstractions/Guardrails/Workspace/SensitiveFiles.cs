namespace LouisAgent.Abstractions.Guardrails.Workspace;

/// <summary>
/// Secret files that neither the agent's file tools nor the web app read or show: <c>.env*</c> and any file ending
/// in <c>.env</c>, any secrets file, keys and certificates, and credential files, the same names the stacks' doors
/// stop on and the build leaves out. A template (<c>.env.example</c>, <c>.sample</c>, <c>.template</c>) or a
/// program's <c>appsettings.*.json</c> is not one: each is committed, so it holds no secrets.
/// </summary>
public static class SensitiveFiles
{
    /// <summary>The files that are secrets by their whole name.</summary>
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "credentials.json", "id_rsa", "id_ed25519", ".secrets"
    };

    /// <summary>The stem a secrets file's name starts with, followed by nothing or by anything but a letter.</summary>
    private const string SecretsStem = "secrets";

    /// <summary>The endings of a file that holds keys or a certificate, or the settings compose passes.</summary>
    private static readonly string[] SecretEndings = [".pem", ".key", ".pfx", ".env"];

    /// <summary>The endings of a template, which documents the settings and holds no secret.</summary>
    private static readonly string[] TemplateEndings = [".example", ".sample", ".template"];

    /// <summary>Whether the file is a secret, kept from the tools and the web app.</summary>
    public static bool IsSensitive(string path)
    {
        string name = Path.GetFileName(path);
        return IsEnvFile(name) || IsSecretsFile(name) || Names.Contains(name) || EndsWithAny(name, SecretEndings);
    }

    /// <summary>A <c>.env</c> file of any kind, its template aside.</summary>
    private static bool IsEnvFile(string name) =>
        name.StartsWith(".env", StringComparison.OrdinalIgnoreCase) && !EndsWithAny(name, TemplateEndings);

    /// <summary>
    /// A secrets file of any kind, such as <c>secrets.json</c>, <c>secrets.yaml</c> or <c>secrets-dev.json</c>, its
    /// template aside; code named <c>SecretStore</c> is not one.
    /// </summary>
    private static bool IsSecretsFile(string name) =>
        name.StartsWith(SecretsStem, StringComparison.OrdinalIgnoreCase)
        && (name.Length == SecretsStem.Length || !char.IsAsciiLetter(name[SecretsStem.Length]))
        && !EndsWithAny(name, TemplateEndings);

    /// <summary>Whether the name ends with any of these, its case ignored.</summary>
    private static bool EndsWithAny(string name, string[] endings) =>
        endings.Any(ending => name.EndsWith(ending, StringComparison.OrdinalIgnoreCase));
}
