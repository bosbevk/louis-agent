using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace LouisAgent.Cli.Tests.Rules;

/// <summary>
/// The compiled chat uses only the parts of Spectre written out here, so a later change can't open another way to the
/// terminal or to the keyboard without this list changing too. It can't see the value of an enum or a constant, which
/// compiles to a plain number, nor a type named only inside an attribute or a string, so a review checks those.
/// </summary>
public class SpectreMembersTests
{
    /// <summary>Every member the chat calls, as the compiler names it.</summary>
    private static readonly string[] Members =
    [
        // Asking whether the terminal shows colour, which writes nothing and reads no key.
        "AnsiCapabilities.Create(TextWriter)",
        "AnsiCapabilities.get_Ansi()",
        "AnsiCapabilities.get_ColorSystem()",

        // Opening the console, with nothing guessed.
        "AnsiConsole.Create(AnsiConsoleSettings)",
        "AnsiConsoleOutput..ctor(TextWriter)",
        "AnsiConsoleSettings..ctor()",
        "AnsiConsoleSettings.set_Ansi(AnsiSupport)",
        "AnsiConsoleSettings.set_ColorSystem(ColorSystemSupport)",
        "AnsiConsoleSettings.set_Enrichment(ProfileEnrichment)",
        "AnsiConsoleSettings.set_Out(IAnsiConsoleOutput)",
        "IAnsiConsole.get_Profile()",
        "Profile.get_Height()",
        "Profile.get_Width()",
        "Profile.set_Height(Int32)",
        "Profile.set_Width(Int32)",
        "ProfileEnrichment..ctor()",
        "ProfileEnrichment.set_UseDefaultEnrichers(Boolean)",

        // Writing a drawing, and the codes that open and close a colour. No member here writes a text.
        "AnsiWriter.ResetStyle()",
        "AnsiWriter.Style(Style, Link)",
        "IAnsiConsole.Write(IRenderable)",
        "IAnsiConsole.WriteAnsi(Action<AnsiWriter>)",

        // Blanking what turns or is typed on the last rows, and the pictures that turn there.
        "AnsiWriter.CursorUp(Int32)",
        "AnsiWriter.EraseInDisplay(Int32)",
        "Known.get_Dots()",
        "Spinner.get_Frames()",
        "Spinner.get_Interval()",

        // Guarding a drawing's pieces. A piece's link is never read, and none is ever made.
        "IRenderable.Measure(RenderOptions, Int32)",
        "IRenderable.Render(RenderOptions, Int32)",
        "Segment..ctor(String, Style, Link)",
        "Segment.get_Style()",
        "Segment.get_Text()",

        // Cutting a text into rows, which measures it and reads nothing in it.
        "Measurement..ctor(Int32, Int32)",
        "Segment..ctor(String)",
        "Segment.CellCount()",
        "Segment.get_LineBreak()",

        // A box and a table around such rows. Neither is ever given a text, which Spectre would read as styling.
        "BoxBorder.get_Rounded()",
        "Grid..ctor()",
        "Grid.AddColumn(GridColumn)",
        "Grid.AddRow(IRenderable[])",
        "GridColumn..ctor()",
        "GridColumn.set_Padding(Padding?)",
        "Padding..ctor(Int32, Int32, Int32, Int32)",
        "Panel..ctor(IRenderable)",
        "Panel.set_Border(BoxBorder)",
        "Panel.set_BorderStyle(Style?)",
        "Panel.set_Padding(Padding?)",
        "Rows..ctor(IRenderable[])",

        // The colours, each by its name or its three parts and never read from a text.
        "Color..ctor(Byte, Byte, Byte)",
        "Color.get_Green()",
        "Color.get_Grey()",
        "Color.get_Maroon()",
        "Color.get_Olive()",
        "Color.get_Teal()",
        "Style..ctor(Color?, Color?, Decoration?)",
        "Style.get_Plain()",
        "Style.op_Equality(Style, Style)",
        "Style.op_Inequality(Style, Style)"
    ];

    /// <summary>Every type the chat names, in a call, a signature or alone.</summary>
    private static readonly string[] Types =
    [
        "AnsiCapabilities", "AnsiConsole", "AnsiConsoleOutput", "AnsiConsoleSettings", "AnsiSupport", "AnsiWriter",
        "BoxBorder", "Color", "ColorSystem", "ColorSystemSupport", "Decoration", "Grid", "GridColumn", "IAnsiConsole",
        "IAnsiConsoleOutput", "IRenderable", "Known", "Link", "Measurement", "Padding", "Panel", "Profile",
        "ProfileEnrichment", "RenderOptions", "Rows", "Segment", "Spinner", "Style"
    ];

    /// <summary>
    /// Words in a name that would mean the chat reads keys past the program's reader, or takes a text for styling.
    /// </summary>
    private static readonly string[] Banned = ["Prompt", "Input", "Markup", "Emoji", "Parse", "Live", "Progress"];

    /// <summary>The members the chat calls are the ones listed, no more and no fewer.</summary>
    [Test]
    public void TheChat_CallsOnlyTheSpectreMembersListed() =>
        Assert.That(ListMembers(), Is.EquivalentTo(Members));

    /// <summary>
    /// The types the chat names are the ones listed, which finds a type used without calling it, by reflection for one.
    /// </summary>
    [Test]
    public void TheChat_NamesOnlyTheSpectreTypesListed() =>
        Assert.That(ListTypes(), Is.EquivalentTo(Types));

    /// <summary>Whatever the lists come to hold, the chat uses no prompt, no input and no reader of markup.</summary>
    [Test]
    public void TheChat_NeverPromptsNorReadsMarkup() =>
        Assert.That(ListMembers().Concat(ListTypes())
            .Where(name => Banned.Any(word => name.Contains(word, StringComparison.Ordinal))), Is.Empty);

    /// <summary>
    /// One file names Spectre's console or its writer of codes, and one other makes what that file holds, so nothing
    /// else can be handed a way around the lock.
    /// </summary>
    [TestCase("Ansi", "TerminalOutput.cs", TestName = "One file names: Spectre's console")]
    [TestCase("new TerminalOutput(", "RichConsole.cs", TestName = "One file names: what holds that console")]
    public void OneFile_NamesTheWayToTheTerminal(string named, string only)
    {
        string chat = Path.Combine(TestPaths.RepoRoot, "src", "hosts", "LouisAgent.Cli");

        var naming = Directory.EnumerateFiles(chat, "*.cs", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains(named, StringComparison.Ordinal))
            .Select(Path.GetFileName);

        Assert.That(naming, Is.EqualTo(new[] { only }));
    }

    /// <summary>Every member of Spectre's the compiled chat refers to, with the types it is given.</summary>
    private static string[] ListMembers() => ReadReferences(reader => reader.MemberReferences
        .Select(handle => Chat.ResolveMember(MetadataTokens.GetToken(handle))!)
        .Where(member => IsSpectres(member.DeclaringType!))
        .Select(Describe));

    /// <summary>Every type of Spectre's the compiled chat refers to.</summary>
    private static string[] ListTypes() => ReadReferences(reader => reader.TypeReferences
        .Select(handle => Chat.ResolveType(MetadataTokens.GetToken(handle)))
        .Where(IsSpectres)
        .Select(DescribeType));

    /// <summary>The compiled chat.</summary>
    private static Module Chat => typeof(CliHost).Module;

    /// <summary>What a reading of the compiled chat's own tables finds, each once.</summary>
    private static string[] ReadReferences(Func<MetadataReader, IEnumerable<string>> read)
    {
        using var file = new PEReader(File.OpenRead(Chat.FullyQualifiedName));
        return [.. read(file.GetMetadataReader()).Distinct().Order(StringComparer.Ordinal)];
    }

    /// <summary>The type is from Spectre.Console or from Spectre.Console.Ansi, which it brings along.</summary>
    private static bool IsSpectres(Type type) =>
        type.Assembly.GetName().Name!.StartsWith("Spectre.", StringComparison.Ordinal);

    /// <summary>A member with its type and what it is given, so two of one name are told apart.</summary>
    private static string Describe(MemberInfo member)
    {
        string name = $"{DescribeType(member.DeclaringType!)}.{member.Name}";
        return member is MethodBase method
            ? $"{name}({string.Join(", ", method.GetParameters().Select(given => DescribeType(given.ParameterType)))})"
            : name;
    }

    /// <summary>A type's name as it is written in code.</summary>
    private static string DescribeType(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } value) return $"{DescribeType(value)}?";
        if (!type.IsGenericType) return type.Name;

        string name = type.Name.Split('`')[0];
        return $"{name}<{string.Join(", ", type.GetGenericArguments().Select(DescribeType))}>";
    }
}
