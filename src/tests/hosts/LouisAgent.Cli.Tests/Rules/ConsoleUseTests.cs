namespace LouisAgent.Cli.Tests.Rules;

/// <summary>
/// Only the screens write to the console, so what the chat shows can't go around the screen that guards and colours
/// it.
/// </summary>
public class ConsoleUseTests
{
    /// <summary>What any file of the chat may name: where the person's lines come from, and Ctrl+C.</summary>
    private static readonly string[] Allowed = ["In", "CancelKeyPress"];

    /// <summary>Outside <c>Screens/</c>, no file names another member of the console, or imports its members.</summary>
    [Test]
    public void OnlyTheScreens_TouchTheConsole()
    {
        string chat = Path.Combine(TestPaths.RepoRoot, "src", "hosts", "LouisAgent.Cli");
        string[] files =
        [
            .. Directory.EnumerateFiles(chat, "*.cs", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(chat, file).Replace('\\', '/'))
                .Where(file => !IsBuilt(file) && !file.StartsWith("Screens/", StringComparison.Ordinal))
        ];

        string[] touching = [.. files.Where(file => TouchesTheConsole(File.ReadAllLines(Path.Combine(chat, file))))];

        Assert.Multiple(() =>
        {
            Assert.That(files, Does.Contain("ConsoleChat.cs"), "the chat's files were read");
            Assert.That(touching, Is.Empty);
        });
    }

    /// <summary>A file the build made, not one of ours.</summary>
    private static bool IsBuilt(string file) =>
        file.StartsWith("bin/", StringComparison.Ordinal) || file.StartsWith("obj/", StringComparison.Ordinal);

    /// <summary>A line of code, comments aside, imports the console or names a member that isn't allowed.</summary>
    private static bool TouchesTheConsole(IEnumerable<string> lines) => lines
        .Select(line => line.Trim())
        .Where(line => !line.StartsWith("//", StringComparison.Ordinal))
        .Any(line => line.StartsWith("using static System.Console", StringComparison.Ordinal)
                     || MembersNamed(line).Except(Allowed).Any());

    /// <summary>Each member named after <c>Console.</c> on the line; a type whose name only ends so isn't it.</summary>
    private static IEnumerable<string> MembersNamed(string line)
    {
        string[] parts = line.Split("Console.");
        for (int i = 1; i < parts.Length; i++)
        {
            if (parts[i - 1].Length > 0 && char.IsLetterOrDigit(parts[i - 1][^1])) continue;
            yield return string.Concat(parts[i].TakeWhile(char.IsLetterOrDigit));
        }
    }
}
