using LouisAgent.DocDiagrams.Arguments;

namespace LouisAgent.DocDiagrams.Tests.Arguments;

/// <summary>
/// What the tool is asked to do: no <c>--docs</c> draws the repository's own docs, <c>--docs</c> draws one folder
/// and never looks for the solution, and a <c>--docs</c> that points nowhere is refused with its reason.
/// </summary>
public class DiagramRequestTests
{
    private string _folder = null!;

    /// <summary>A folder to stand for the repository (with a <c>demos</c> folder) and for a root.</summary>
    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("request-").FullName;
        Directory.CreateDirectory(Path.Combine(_folder, "demos"));
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    /// <summary>Without <c>--docs</c> the roots are the repository's, found from where the tool runs.</summary>
    [Test]
    public void WithoutDocs_TheRootsAreTheRepositorys()
    {
        bool parsed = DiagramRequest.TryParse([], () => _folder, out var request, out _);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.True);
            Assert.That(request.Roots, Is.EqualTo(DiagramSync.Roots(_folder)));
            Assert.That(request.RelativeTo, Is.EqualTo(_folder));
            Assert.That(request.Check, Is.False);
        });
    }

    /// <summary>With <c>--docs</c> the one folder is the only root, and the solution is never looked for.</summary>
    [Test]
    public void WithDocs_TheFolderIsTheOnlyRoot_AndTheRepositoryIsNotLookedFor()
    {
        string notFound() => throw new InvalidOperationException("The repository was looked for.");

        bool parsed = DiagramRequest.TryParse(["--docs", _folder, "--check"], notFound, out var request, out _);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.True);
            Assert.That(request.Roots, Is.EqualTo(new[] { _folder }));
            Assert.That(request.RelativeTo, Is.EqualTo(_folder));
            Assert.That(request.Check, Is.True);
        });
    }

    /// <summary>A <c>--docs</c> with nothing after it, or another option after it, is refused saying so.</summary>
    [TestCase("--docs")]
    [TestCase("--docs", "--check")]
    public void DocsWithoutAFolder_IsRefused(params string[] args)
    {
        bool parsed = DiagramRequest.TryParse(args, () => _folder, out _, out string refusal);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(refusal, Is.EqualTo("--docs needs a folder after it."));
        });
    }

    /// <summary>A <c>--docs</c> folder that is not there is refused, naming it.</summary>
    [Test]
    public void DocsThatDoNotExist_AreRefused_NamingTheFolder()
    {
        string missing = Path.Combine(_folder, "nowhere");

        bool parsed = DiagramRequest.TryParse(["--docs", missing], () => _folder, out _, out string refusal);

        Assert.Multiple(() =>
        {
            Assert.That(parsed, Is.False);
            Assert.That(refusal, Is.EqualTo($"The folder {missing} given to --docs does not exist."));
        });
    }
}
