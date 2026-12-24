namespace LouisAgent.Cli.Tests.Rules;

/// <summary>
/// Only the screens write to the console, so what the chat shows can't go around the screen that guards and colours
/// it.
/// </summary>
public class ConsoleUseTests
{
    /// <summary>What any file of the chat may name: where the person's lines come from, and Ctrl+C.</summary>
    private static readonly string[] Allowed = ["In", "CancelKeyPress"];

    /// <summary>
    /// Every file that touches the console, and all it touches there. The rich screen and the class that holds its lock
    /// aren't among them: they write through what they are handed, and a log line under that lock could hold up both.
    /// </summary>
    private static readonly Dictionary<string, string[]> Touches = new()
    {
        ["CliHost.cs"] = ["In"],
        ["ConsoleChat.cs"] = ["CancelKeyPress", "In"],
        ["Screens/ChatScreens.cs"] = ["Error", "Out"],
        ["Screens/TerminalFacts.cs"] = ["IsErrorRedirected", "IsInputRedirected", "IsOutputRedirected", "Out"],
        ["Screens/Plain/GreyText.cs"] = ["ForegroundColor"],
        ["Screens/Plain/PlainScreen.cs"] = ["Error", "Out"],
        ["Screens/Rich/TerminalSettings.cs"] = ["OutputEncoding"],
        ["Screens/Rich/Live/ScreenLog.cs"] = ["SetError"],
        ["Screens/Rich/Typing/KeyboardLines.cs"] = ["In", "SetIn"],
        [Keyboard] = ["KeyAvailable", "ReadKey"]
    };

    /// <summary>
    /// The one file that takes keys from the keyboard: to throw early ones away, and to hand each other one to the line
    /// that a program's reader is given.
    /// </summary>
    private const string Keyboard = "Screens/Rich/Typing/Keyboard.cs";

    /// <summary>
    /// What would read the keyboard around the reader a program put in front, or make .NET throw that reader away.
    /// </summary>
    private static readonly string[] PastTheReader = ["InputEncoding", "OpenStandardInput"];

    /// <summary>What takes a key from the keyboard, which one file alone may do.</summary>
    private static readonly string[] TakesAKey = ["ReadKey", "KeyAvailable"];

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

    /// <summary>
    /// Each file touches only the part of the console it is there for, so nothing reaches the terminal around the class
    /// that guards it.
    /// </summary>
    [Test]
    public void EachFile_TouchesOnlyItsPartOfTheConsole()
    {
        var touches = ReadCode()
            .Select(file => (file.Name, Members: file.Lines.SelectMany(MembersNamed).Distinct().Order().ToArray()))
            .Where(file => file.Members.Length > 0)
            .ToDictionary(file => file.Name, file => file.Members);

        Assert.Multiple(() =>
        {
            Assert.That(touches.Keys, Is.EquivalentTo(Touches.Keys));
            foreach (var (file, members) in touches)
                Assert.That(members, Is.EqualTo(Touches.GetValueOrDefault(file, [])), file);
        });
    }

    /// <summary>
    /// Every line a person types comes through the program's own reader, since no file reads past it. One takes keys
    /// from the keyboard, so there is one place to look for what became of a key.
    /// </summary>
    [Test]
    public void NothingReadsTheConsole_PastTheProgramsReader() => Assert.Multiple(() =>
    {
        Assert.That(FilesNaming(PastTheReader), Is.Empty);
        Assert.That(FilesNaming(TakesAKey), Is.EqualTo(new[] { Keyboard }));
    });

    /// <summary>
    /// A message may name the console to a person, as a comment may. The code after either is still read, also after a
    /// message on one line.
    /// </summary>
    [Test]
    public void OnlyComments_AndTheWordsOfAMessage_AreNoCode()
    {
        string[] lines =
        [
            "    // Console.One",
            "    [Description(\"\"\"",
            "    Call Console.Two.",
            "    \"\"\")]",
            "    Console.Three();",
            "    [Description(\"\"\"Call Console.Four.\"\"\")] Console.Five();",
            "    Console.Six();"
        ];

        Assert.That(CodeOf(lines).SelectMany(MembersNamed), Is.EqualTo(new[] { "Three", "Five", "Six" }));
    }

    /// <summary>The files with one of these words in their code.</summary>
    private static IEnumerable<string> FilesNaming(string[] words) =>
        ReadCode().Where(file => file.Lines.Any(line => words.Any(line.Contains))).Select(file => file.Name);

    /// <summary>The lines of code, without the comments and the words of a message.</summary>
    private static IEnumerable<string> CodeOf(IEnumerable<string> lines)
    {
        const string start = "[Description(\"\"\"", end = "\"\"\")]";
        bool isMessage = false;
        foreach (string line in lines.Select(line => line.Trim()))
        {
            isMessage |= line.StartsWith(start, StringComparison.Ordinal);
            int ends = isMessage ? line.IndexOf(end, StringComparison.Ordinal) : -1;
            if (isMessage && ends < 0) continue;

            string code = isMessage ? line[(ends + end.Length)..] : line;
            isMessage = false;
            if (!code.StartsWith("//", StringComparison.Ordinal)) yield return code;
        }
    }

    /// <summary>Every file of the chat with its lines of code.</summary>
    private static IEnumerable<(string Name, string[] Lines)> ReadCode()
    {
        string chat = Path.Combine(TestPaths.RepoRoot, "src", "hosts", "LouisAgent.Cli");
        return Directory.EnumerateFiles(chat, "*.cs", SearchOption.AllDirectories)
            .Select(file => (Name: Path.GetRelativePath(chat, file).Replace('\\', '/'), Path: file))
            .Where(file => !IsBuilt(file.Name))
            .Select(file => (file.Name, CodeOf(File.ReadAllLines(file.Path)).ToArray()));
    }

    /// <summary>A file the build made, not one of ours.</summary>
    private static bool IsBuilt(string file) =>
        file.StartsWith("bin/", StringComparison.Ordinal) || file.StartsWith("obj/", StringComparison.Ordinal);

    /// <summary>A line of code imports the console or names a member that isn't allowed.</summary>
    private static bool TouchesTheConsole(IEnumerable<string> lines) => CodeOf(lines)
        .Any(line => line.StartsWith("using static System.Console", StringComparison.Ordinal)
                     || MembersNamed(line).Except(Allowed).Any());

    /// <summary>
    /// Each member named after <c>Console.</c> on the line; a type whose name only ends so isn't it, nor is Spectre's
    /// namespace.
    /// </summary>
    private static IEnumerable<string> MembersNamed(string line)
    {
        string[] parts = line.Split("Console.");
        for (int i = 1; i < parts.Length; i++)
        {
            if (parts[i - 1].Length > 0 && char.IsLetterOrDigit(parts[i - 1][^1])) continue;
            if (parts[i - 1].EndsWith("Spectre.", StringComparison.Ordinal)) continue;
            yield return string.Concat(parts[i].TakeWhile(char.IsLetterOrDigit));
        }
    }
}
