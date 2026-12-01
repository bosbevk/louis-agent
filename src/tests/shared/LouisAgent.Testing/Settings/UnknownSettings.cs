using System.Text.Json;

namespace LouisAgent.Testing.Settings;

/// <summary>
/// The keys a program is given that its appsettings.json doesn't name: what its appsettings.{Environment}.json files
/// and its launch profiles set, and what a container of it is given. A key under a map or a list the file leaves open
/// counts as named, and the platform's own variables, the host's, .NET's, OpenTelemetry's and git's, aren't settings.
/// </summary>
public static class UnknownSettings
{
    /// <summary>Where the platform's own variables start: what a host, .NET, OpenTelemetry and git read.</summary>
    private static readonly string[] PlatformPrefixes = ["ASPNETCORE_", "DOTNET_", "OTEL_", "GIT_CONFIG_"];

    /// <summary>What a launch profile may set that is the host's and no setting: where its .env files are.</summary>
    private const string ConfigDirectory = "CONFIG_DIRECTORY";

    /// <summary>The settings files beside a program, each for one environment.</summary>
    private static readonly string[] EnvironmentFiles =
        ["appsettings.Development.json", "appsettings.Docker.json", "appsettings.Production.json"];

    /// <summary>How the files are read: with the comments a launch profile or an appsettings file may hold.</summary>
    private static readonly JsonDocumentOptions Lenient = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>
    /// Each key the program's environment files and launch profiles set that its appsettings.json doesn't name, with
    /// where it is.
    /// </summary>
    public static IReadOnlyList<string> In(string programFolder) =>
        Among(programFolder, EnvironmentFiles
            .Select(file => Path.Combine(programFolder, file))
            .Where(File.Exists)
            .SelectMany(file => Paths(file).Select(path => (Where: Path.GetFileName(file), path.Key)))
            .Concat(ProfileKeys(Path.Combine(programFolder, "Properties", "launchSettings.json"))));

    /// <summary>
    /// Each of these keys, a container's environment among them, that the program's appsettings.json doesn't name,
    /// with where it is; the platform's own variables left out.
    /// </summary>
    public static IReadOnlyList<string> Among(string programFolder, IEnumerable<(string Where, string Key)> given)
    {
        var named = Paths(Path.Combine(programFolder, "appsettings.json")).ToList();

        return
        [
            .. given.Where(entry => !IsPlatforms(entry.Key) && !IsNamed(entry.Key, named))
                .Select(entry => $"{entry.Where}: {entry.Key}")
        ];
    }

    /// <summary>Whether a variable is the platform's own, read by the host, .NET, OpenTelemetry or git.</summary>
    private static bool IsPlatforms(string key) =>
        key == ConfigDirectory || PlatformPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal));

    /// <summary>Whether the file names the key, itself or as a map or a list it sits under.</summary>
    private static bool IsNamed(string key, IReadOnlyList<(string Key, bool Open)> named) =>
        named.Any(path => string.Equals(path.Key, key, StringComparison.OrdinalIgnoreCase) ||
                          path.Open && key.StartsWith($"{path.Key}:", StringComparison.OrdinalIgnoreCase));

    /// <summary>Every key a settings file holds, each value and each empty map or list, the last marked open.</summary>
    private static IEnumerable<(string Key, bool Open)> Paths(string file)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(file), Lenient);
        return [.. PathsUnder(document.RootElement, "")];
    }

    /// <summary>The keys under one element, its own path written before each, as configuration joins them.</summary>
    private static IEnumerable<(string Key, bool Open)> PathsUnder(JsonElement element, string prefix) =>
        element.ValueKind switch
        {
            JsonValueKind.Object when element.EnumerateObject().Any() => element.EnumerateObject()
                .SelectMany(property => PathsUnder(property.Value, Joined(prefix, property.Name))),
            JsonValueKind.Array when element.GetArrayLength() > 0 => element.EnumerateArray()
                .SelectMany((item, index) => PathsUnder(item, Joined(prefix, $"{index}"))),
            JsonValueKind.Object or JsonValueKind.Array => [(prefix, true)],
            _ => [(prefix, false)],
        };

    /// <summary>A key under another, joined as configuration joins them.</summary>
    private static string Joined(string prefix, string name) => prefix.Length == 0 ? name : $"{prefix}:{name}";

    /// <summary>Each setting a launch profile gives, as its configuration key, with the profile it is in.</summary>
    private static IEnumerable<(string Where, string Key)> ProfileKeys(string launchSettings)
    {
        if (!File.Exists(launchSettings)) return [];

        using var document = JsonDocument.Parse(File.ReadAllText(launchSettings), Lenient);
        return
        [
            .. from profile in document.RootElement.GetProperty("profiles").EnumerateObject()
            where profile.Value.TryGetProperty("environmentVariables", out _)
            from variable in profile.Value.GetProperty("environmentVariables").EnumerateObject()
            select ($"launch profile {profile.Name}", variable.Name.Replace("__", ":", StringComparison.Ordinal))
        ];
    }
}
