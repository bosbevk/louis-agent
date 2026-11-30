using System.Text.RegularExpressions;
using LouisAgent.Core.Tests.Layout.Reading;

namespace LouisAgent.Core.Tests.Boundaries;

/// <summary>
/// The diagrams are two projects: what a diagram is, and what builds one. <c>LouisAgent.Diagrams</c> says what a
/// diagram is, so a pack's tool or an agent that only writes or reads one takes it and no drawing code. That only
/// holds while it never reaches for what builds one.
/// </summary>
public partial class DiagramsProjectTests
{
    private const string Diagrams = "src/web/LouisAgent.Diagrams", Engine = "src/web/LouisAgent.Diagrams.Engine";

    /// <summary>The endings of a type's name that say it builds a diagram, as <c>GraphLayout</c> does.</summary>
    private static readonly string[] BuilderEndings =
        ["Layout", "Renderer", "Renderers", "Drawing", "Router", "Style", "Look"];

    /// <summary>
    /// Whether a type builds a diagram, by its name: <c>GraphLayout</c> and <c>SvgWriter</c> do, and
    /// <c>GraphSpec</c> doesn't.
    /// </summary>
    private static bool IsABuilder(string type) => type == "SvgWriter" || BuilderEndings.Any(type.EndsWith);

    /// <summary>
    /// A project's own references, each as its kind and the project or package it names; what the shared build files
    /// add to every packable project is not the project's.
    /// </summary>
    private static List<string> References(string project)
    {
        string name = project[(project.LastIndexOf('/') + 1)..];
        string path = Path.Combine(TestPaths.RepoRoot, project, $"{name}.csproj");
        return
        [
            .. ProjectFile.Parse(File.ReadAllText(path), project).Dependencies
                .Where(IsAReference)
                .Select(reference => $"{reference.Kind} {reference.Target}")
        ];
    }

    /// <summary>Whether a dependency is a reference to a project or a package, not a using.</summary>
    private static bool IsAReference(Dependency dependency) =>
        dependency.Kind is DependencyKind.ProjectReference or DependencyKind.PackageReference;

    /// <summary>What a diagram is references the enum-name parser and nothing else: no project, no package.</summary>
    [Test]
    public void TheDiagramsProject_ReferencesOnlyTheEnumNameParser() =>
        Assert.That(References(Diagrams), Is.EqualTo(new[] { "ProjectReference LouisAgent.Choices" }));

    /// <summary>What builds a diagram references what a diagram is, and no package.</summary>
    [Test]
    public void TheEngine_ReferencesTheDiagrams_AndNoPackage() =>
        Assert.That(References(Engine), Is.EqualTo(new[] { "ProjectReference LouisAgent.Diagrams" }));

    /// <summary>
    /// What a diagram is holds no layout, no renderer, no drawing, no look and no writer, and names nothing of
    /// the engine's namespace.
    /// </summary>
    [Test]
    public void TheDiagramsProject_HoldsNothingThatBuildsADiagram()
    {
        var sources = ProjectSources.Of(Diagrams).Select(source => CodeFile.Parse(source.Text, source.Path)).ToList();
        var builders = sources.SelectMany(code => code.CodeTypes.Where(IsABuilder)
            .Select(type => $"{code.Where}: {type}")).ToList();
        var reaching = sources.SelectMany(code => code.Dependencies)
            .Where(dependency => dependency.Reaches("LouisAgent.Diagrams.Engine"))
            .Select(dependency => dependency.ToString()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(sources, Is.Not.Empty);
            Assert.That(builders, Is.Empty, string.Join('\n', builders));
            Assert.That(reaching, Is.Empty, "a file of the diagrams names the engine's namespace");
        });
    }

    /// <summary>
    /// One builder puts every picture together, so no drawing writes a title, a light behind its top or
    /// a caption of its own. A cards picture keeps its own lights, one behind each highlighted card, and the
    /// ticket is a card in a chat with a look of its own.
    /// </summary>
    [Test]
    public void NoDrawing_WritesItsOwnTitleLightOrCaption()
    {
        var drawings = ProjectSources.Of(Engine).Where(source => source.Path.Contains("/Svg/Renderers/") &&
                                                       !source.Path.EndsWith("/PictureBuilder.cs")).ToList();
        string[] shared = ["\"mrq-title\"", "\"caption\"", ".Write(SvgTheme"];
        var own = drawings.Where(source => !source.Path.EndsWith("/TicketRenderer.cs"))
            .SelectMany(source => shared.Where(source.Text.Contains).Select(part => $"{source.Path}: {part}"))
            .Concat(drawings.Where(source => source.Text.Contains("\"mrq-light\"") &&
                                             !source.Path.EndsWith("/OverviewDrawing.cs"))
                .Select(source => $"{source.Path}: a light")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(drawings, Has.Count.GreaterThan(10));
            Assert.That(own, Is.Empty, string.Join('\n', own));
        });
    }

    /// <summary>Every file of the engine is in the engine's namespace.</summary>
    [Test]
    public void EveryFileOfTheEngine_IsInItsNamespace()
    {
        var astray = ProjectSources.Of(Engine)
            .Select(source => CodeFile.Parse(source.Text, source.Path))
            .Where(code => code.Namespaces.Any(declared => declared is null ||
                                                           !new Dependency(declared, DependencyKind.Using, code.Where)
                                                               .Reaches("LouisAgent.Diagrams.Engine")))
            .Select(code => code.Where).ToList();

        Assert.That(astray, Is.Empty, string.Join('\n', astray));
    }

    /// <summary>
    /// A class a rule of a style is for. It finds <c>ground</c> in ".ground { fill" and <c>arrow</c> in
    /// ".arrow.tone-", and nothing in ".Select(" or in "opacity: .78".
    /// </summary>
    [GeneratedRegex(@"\.([a-z][a-z-]*[a-z])[ .,{]", RegexOptions.NonBacktracking)]
    private static partial Regex StyledClass();

    /// <summary>
    /// A text written in code, which is where a drawing names a shape's classes. It finds <c>pic-line reads</c>
    /// in <c>"pic-line reads"</c>, and nothing outside quotes.
    /// </summary>
    [GeneratedRegex("\"([^\"]*)\"", RegexOptions.NonBacktracking)]
    private static partial Regex Written();

    /// <summary>
    /// Every rule of the style every picture carries, and of the docs' frame's, is for a class some drawing writes
    /// Every picture's file holds that style, so a rule for a look no kind is drawn in any more would be in all of
    /// them.
    /// </summary>
    [Test]
    public void EveryRuleOfTheStyleEveryPictureCarries_IsForAClassADrawingWrites()
    {
        var sources = ProjectSources.Of(Engine).ToList();
        string style = sources.Single(source => source.Path.EndsWith("/Svg/Theme/SvgStyle.cs")).Text;
        var written = sources.Where(source => !source.Path.Contains("/Svg/Theme/"))
            .SelectMany(source => Written().Matches(source.Text).SelectMany(text => text.Groups[1].Value.Split(' ')))
            .ToHashSet(StringComparer.Ordinal);

        var unused = StyledClass().Matches(style).Select(rule => rule.Groups[1].Value).Distinct()
            .Where(name => !written.Contains(name)).Order(StringComparer.Ordinal);

        Assert.That(unused, Is.Empty, "a rule for a class no drawing writes: take it out of the style");
    }

    /// <summary>
    /// A fade is named once, with the way it runs and where its stops are, beside the style that colours it
    /// A drawing asks for a fade by its name and writes none of that itself, so no two drawings hold the same stops.
    /// </summary>
    [Test]
    public void NoDrawing_WritesHowAFadeRuns()
    {
        var writing = ProjectSources.Of(Engine)
            .Where(source => source.Path.Contains("/Svg/Renderers/"))
            .Where(source => source.Text.Contains("PaintRun."))
            .Select(source => source.Path[(Engine.Length + 1)..]).Order(StringComparer.Ordinal);

        Assert.That(writing, Is.Empty, "a drawing that says how a fade runs: name the fade beside its style");
    }
}
