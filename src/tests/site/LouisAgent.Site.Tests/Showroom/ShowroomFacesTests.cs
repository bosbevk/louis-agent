using LouisAgent.Choices;
using LouisAgent.Web.Components.Site.Showroom.Mock;

namespace LouisAgent.Site.Tests.Showroom;

/// <summary>
/// The faces the showroom's brands wear, as the site's build has them. Each brand's class gives its three faces, and
/// each face is the framework's own file beside its open licence, so no third party sees a visitor.
/// </summary>
public class ShowroomFacesTests
{
    /// <summary>What a face's address holds before the path of a file of the framework's web.</summary>
    private const string FrameworkAddress = "url(\"../_content/LouisAgent.Web/";

    private static readonly SassStylesheet Css = SassStylesheet.Of("LouisAgent.Site");

    private static readonly string FrameworkFiles =
        Path.Combine(TestPaths.RepoRoot, "src/web/LouisAgent.Web/wwwroot");

    /// <summary>The path of the framework's file a face points at, or nothing when it points elsewhere.</summary>
    private static string ReadFrameworkFile(string face)
    {
        var parts = face.Split(FrameworkAddress);
        return parts.Length > 1 ? parts[1].Split('"')[0] : "";
    }

    /// <summary>Each face the build declares, from its opening brace to its closing one.</summary>
    private static List<string> ReadFontFaces() =>
    [
        .. Css.Read().Split("@font-face").Skip(1)
            .Where(rest => rest.TrimStart().StartsWith('{'))
            .Select(rest => rest[..(rest.IndexOf('}') + 1)])
    ];

    /// <summary>The rule a selector opens in the build, up to its closing brace.</summary>
    private static string ReadRule(string selector)
    {
        var css = Css.Read();
        var start = css.IndexOf(selector + " {", StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThanOrEqualTo(0), $"no rule for {selector}");
        return css[start..css.IndexOf('}', start)];
    }

    /// <summary>
    /// Each brand's faces have their three roles, its display face first (mockup 0): a coastal boutique, a farm
    /// bistro, an established firm, each with a fallback a browser already has.
    /// </summary>
    [TestCase(MockFont.Cormorant, "Cormorant Garamond", "Jost", "Jost")]
    [TestCase(MockFont.Gloock, "Gloock", "Lora", "Josefin Sans")]
    [TestCase(MockFont.Bodoni, "Bodoni Moda", "Hanken Grotesk", "Hanken Grotesk")]
    public void ABrandsFaces_HaveTheirThreeRoles(MockFont font, string display, string text, string caps)
    {
        var rule = ReadRule($".font-{font.Wire()}");

        // Each family keeps its quotes: a name such as "Bodoni 72" is no family without them.
        Assert.Multiple(() =>
        {
            Assert.That(rule, Does.Contain($"--mock-face: \"{display}\", "));
            Assert.That(rule, Does.Contain($"--mock-text: \"{text}\", "));
            Assert.That(rule, Does.Contain($"--mock-caps: \"{caps}\", "));
        });
    }

    /// <summary>Every face a mock can wear has its class, the plain ones too.</summary>
    [Test]
    public void EveryMockFont_HasItsClass() =>
        Assert.That(Enum.GetValues<MockFont>().Where(font => !Css.Read().Contains($".font-{font.Wire()} {{")),
            Is.Empty);

    /// <summary>
    /// The faces are the framework's own files: each declared face is in its wwwroot beside its family's open
    /// licence, shows its fallback until it loads, and nothing comes from another host.
    /// </summary>
    [Test]
    public void EveryFace_IsTheFrameworksOwn_WithItsLicence()
    {
        var faces = ReadFontFaces();
        var files = faces.Select(ReadFrameworkFile)
            .Select(file => Path.Combine(FrameworkFiles, file)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(faces.Where(face => face.Contains("/fonts/showroom/")), Has.Exactly(9).Items,
                "seven families, two with their italics");
            Assert.That(files.Where(file => !File.Exists(file)), Is.Empty);
            Assert.That(files.Where(file => !File.Exists(Path.Combine(Path.GetDirectoryName(file)!, "OFL.txt"))),
                Is.Empty, "each beside its licence");
            Assert.That(faces.Where(face => !face.Contains("font-display: swap")), Is.Empty);
            Assert.That(faces.Where(face => face.Contains("http")), Is.Empty, "no other host");
        });
    }

    /// <summary>Every family a brand names is a face the build declares.</summary>
    [TestCase("Cormorant Garamond")]
    [TestCase("Jost")]
    [TestCase("Gloock")]
    [TestCase("Lora")]
    [TestCase("Josefin Sans")]
    [TestCase("Bodoni Moda")]
    [TestCase("Hanken Grotesk")]
    public void ABrandsFamily_IsDeclared(string family) =>
        Assert.That(ReadFontFaces(), Has.Some.Contain($"font-family: \"{family}\""));
}
