namespace LouisAgent.Testing.Containers;

/// <summary>
/// The settings a container is given by name: a compose service's environment block, and the env of an Azure app's
/// yaml. Each comes back as its configuration key with where it was written, for a test to hold to the program's
/// appsettings.json. Read line by line, no YAML parser: the files are ours and keep one shape.
/// </summary>
public static class ContainerSettings
{
    /// <summary>How deep a compose service's own keys sit.</summary>
    private const string ServiceIndent = "  ";

    /// <summary>How deep a key of a service's environment block sits.</summary>
    private const string VariableIndent = "      ";

    /// <summary>Each variable the compose service sets in its environment block, as its configuration key.</summary>
    public static IReadOnlyList<(string Where, string Key)> OfComposeService(string composeFile, string service)
    {
        string[] lines = File.ReadAllLines(composeFile);
        int start = Array.IndexOf(lines, $"{ServiceIndent}{service}:");
        int environment = Array.FindIndex(lines, Math.Max(start, 0), line => line == "    environment:");

        return
        [
            .. lines.Skip(environment + 1)
                .TakeWhile(line => line.Length == 0 || line.StartsWith(VariableIndent, StringComparison.Ordinal))
                .Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith('#'))
                .Select(line => ($"compose service {service}", KeyOf(line[..line.IndexOf(':')])))
        ];
    }

    /// <summary>Each variable the app's container is given in its yaml's env, as its configuration key.</summary>
    public static IReadOnlyList<(string Where, string Key)> OfAppYaml(string yamlFile)
    {
        string[] lines = [.. File.ReadAllLines(yamlFile).Select(line => line.Trim())];
        int env = Array.IndexOf(lines, "env:");
        int end = Array.IndexOf(lines, "resources:", env);

        return
        [
            .. lines[(env + 1)..end]
                .Where(line => line.StartsWith("- name: ", StringComparison.Ordinal))
                .Select(line => ($"yaml {Path.GetFileName(yamlFile)}", KeyOf(line["- name: ".Length..])))
        ];
    }

    /// <summary>A variable's name as the configuration key it sets.</summary>
    private static string KeyOf(string variable) => variable.Trim().Replace("__", ":", StringComparison.Ordinal);
}
