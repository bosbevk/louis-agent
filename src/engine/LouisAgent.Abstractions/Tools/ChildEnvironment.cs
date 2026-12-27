namespace LouisAgent.Abstractions.Tools;

/// <summary>
/// Which of the host's environment variables a child process the agent starts never sees: every host setting, the
/// cloud's own secrets, and any name that says it holds a key, a secret or a token.
/// </summary>
/// <remarks>
/// A deny-list by shape. A .NET host reads a setting from a variable whose name holds <c>__</c> or a colon, which is
/// how every key and connection string reaches it, so removing those names catches a secret by where it comes from,
/// whatever it is called; the tools a child runs read single-underscore names and keep them. The platform's injected
/// names and the word list catch what doesn't come in as a setting.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/configuration-providers">.NET: configuration providers</seealso>
/// <seealso href="https://cwe.mitre.org/data/definitions/526.html">CWE-526: exposure of sensitive information through environment variables</seealso>
/// <seealso href="https://learn.microsoft.com/azure/app-service/reference-app-settings">Azure App Service: environment variables</seealso>
public static class ChildEnvironment
{
    /// <summary>
    /// What marks a host setting in an environment variable's name: the double underscore every platform takes, and
    /// the colon .NET writes a setting's own name with.
    /// </summary>
    private static readonly string[] SettingSeparators = ["__", ":"];

    /// <summary>The prefixes of the variables Azure adds for connection strings and app settings.</summary>
    private static readonly string[] PlatformPrefixes =
    [
        "CUSTOMCONNSTR_", "SQLCONNSTR_", "SQLAZURECONNSTR_", "MYSQLCONNSTR_", "POSTGRESQLCONNSTR_", "APIHUBCONNSTR_",
        "DOCDBCONNSTR_", "EVENTHUBCONNSTR_", "NOTIFICATIONHUBCONNSTR_", "REDISCACHECONNSTR_", "SERVICEBUSCONNSTR_",
        "APPSETTING_"
    ];

    /// <summary>The variables Azure adds for its managed identity and its sign-in.</summary>
    private static readonly HashSet<string> PlatformNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "IDENTITY_ENDPOINT", "IDENTITY_HEADER", "MSI_ENDPOINT", "MSI_SECRET", "WEBSITE_AUTH_ENCRYPTION_KEY"
    };

    /// <summary>A part of a name, between its underscores, that says the variable holds a secret.</summary>
    private static readonly HashSet<string> SecretWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "KEY", "APIKEY", "SECRET", "TOKEN", "PASSWORD", "PASSWD", "SALT", "CREDENTIALS"
    };

    /// <summary>Git's settings by environment, <c>GIT_CONFIG_KEY_0</c>, which name a setting and hold none.</summary>
    private const string GitConfigKey = "GIT_CONFIG_KEY_";

    /// <summary>The OpenTelemetry exporter's headers, which carry its key.</summary>
    private const string TelemetryHeaders = "OTEL_EXPORTER_OTLP_";

    /// <summary>Takes out of a child's environment every variable it must never see.</summary>
    public static void Clean(IDictionary<string, string?> environment)
    {
        foreach (string name in environment.Keys.Where(IsWithheld).ToList()) environment.Remove(name);
    }

    /// <summary>A child process never sees a variable of this name.</summary>
    public static bool IsWithheld(string name) =>
        SettingSeparators.Any(separator => name.Contains(separator, StringComparison.Ordinal))
        || PlatformNames.Contains(name)
        || PlatformPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        || IsTelemetryHeaders(name)
        || NamesASecret(name);

    /// <summary>The exporter's headers, for every signal or one.</summary>
    private static bool IsTelemetryHeaders(string name) =>
        name.StartsWith(TelemetryHeaders, StringComparison.OrdinalIgnoreCase)
        && name.EndsWith("_HEADERS", StringComparison.OrdinalIgnoreCase);

    /// <summary>One of the name's parts is a word for a secret; git's setting names aside.</summary>
    private static bool NamesASecret(string name) =>
        !name.StartsWith(GitConfigKey, StringComparison.OrdinalIgnoreCase)
        && name.Split('_').Any(SecretWords.Contains);
}
