using LouisAgent.Abstractions.Messages;
using LouisAgent.Testing.Messages;
using LouisAgent.Testing.Messages.Holes;

namespace LouisAgent.Testing.Containers;

/// <summary>
/// What a compose service mounts, each its source and where it lands in the container, read from that service's own
/// volumes block, so a test holds one service's mounts and never another's. Read line by line, no YAML parser: the
/// files are ours and keep one shape.
/// </summary>
public static class ComposeMounts
{
    /// <summary>How deep a service's name sits under services:.</summary>
    private const string ServiceIndent = "  ";

    /// <summary>How deep a service's own keys sit.</summary>
    private const string KeyIndent = "    ";

    /// <summary>How deep an entry of a service's volumes block sits.</summary>
    private const string EntryIndent = "      ";

    /// <summary>The services the file declares, by name, in its order.</summary>
    public static IReadOnlyList<string> Services(string composeFile)
    {
        string[] lines = File.ReadAllLines(composeFile);
        int start = Array.IndexOf(lines, "services:");

        return
        [
            .. lines.Skip(start + 1)
                .TakeWhile(line => line.Length == 0 || line.StartsWith(' ') || line.StartsWith('#'))
                .Where(line => line.StartsWith(ServiceIndent, StringComparison.Ordinal) && line.Length > 2 &&
                               line[2] != ' ' && line[2] != '#' && line.EndsWith(':'))
                .Select(line => line.Trim().TrimEnd(':'))
        ];
    }

    /// <summary>Each mount of the service, its source as written and its place in the container.</summary>
    public static IReadOnlyList<(string Source, string Target)> Of(string composeFile, string service)
    {
        string[] lines = File.ReadAllLines(composeFile);
        int start = Array.IndexOf(lines, $"{ServiceIndent}{service}:");

        // A service the file hasn't is refused, so a test is never handed another service's mounts.
        if (start < 0)
        {
            var missing = new NoComposeServiceHoles(service, composeFile);
            throw new InvalidOperationException(MessageText.Format(TestingText.NoComposeService, missing));
        }

        // The service's block ends where a line sits no deeper than its name.
        int end = Array.FindIndex(lines, start + 1, line => line.Length > 0 && !line.StartsWith(KeyIndent) &&
                                                            !line.TrimStart().StartsWith('#'));
        string[] block = lines[(start + 1)..(end < 0 ? lines.Length : end)];
        int volumes = Array.IndexOf(block, $"{KeyIndent}volumes:");
        if (volumes < 0) return [];

        return
        [
            .. block.Skip(volumes + 1)
                .TakeWhile(line => line.Length == 0 || line.StartsWith(EntryIndent, StringComparison.Ordinal))
                .Select(line => line.Trim())
                .Where(line => line.StartsWith("- ", StringComparison.Ordinal))
                .Select(line => MountOf(line[2..].Trim('"')))
        ];
    }

    /// <summary>A mount's source and target, any mode after them left off.</summary>
    private static (string Source, string Target) MountOf(string entry)
    {
        string[] parts = entry.Split(':');
        return (parts[0], parts[1]);
    }
}
