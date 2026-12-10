using LouisAgent.Api.Site.Files;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Api.Tests.Site.Files;

/// <summary>A page drawn on the server reads the site's files from its web root; a missing one is none.</summary>
public class WebRootFilesTests
{
    private string _root = null!;

    [SetUp]
    public void CreateRoot()
    {
        _root = Path.Combine(Path.GetTempPath(), $"web-root-files-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_root, "evals"));
    }

    [TearDown]
    public void DeleteRoot() => Directory.Delete(_root, recursive: true);

    /// <summary>A file in the web root reads back as it was written.</summary>
    [Test]
    public async Task AFileInTheWebRoot_ReadsBack()
    {
        await File.WriteAllTextAsync(Path.Combine(_root, "evals", "guide.json"), "{\"id\":\"run\"}");
        using var webRoot = new PhysicalFileProvider(_root);

        await using var stream = await new WebRootFiles(webRoot).OpenReadAsync("evals/guide.json");

        Assert.That(stream, Is.Not.Null);
        using var reader = new StreamReader(stream!);
        Assert.That(await reader.ReadToEndAsync(), Is.EqualTo("{\"id\":\"run\"}"));
    }

    /// <summary>A file is found by its own name, a space in it too, since a path is never an escaped address.</summary>
    [Test]
    public async Task AFileWithASpaceInItsName_IsFound()
    {
        await File.WriteAllTextAsync(Path.Combine(_root, "evals", "the guide.json"), "{}");
        using var webRoot = new PhysicalFileProvider(_root);

        await using var stream = await new WebRootFiles(webRoot).OpenReadAsync("evals/the guide.json");

        Assert.That(stream, Is.Not.Null);
    }

    /// <summary>A file the web root doesn't hold is none.</summary>
    [Test]
    public async Task AMissingFile_IsNone()
    {
        using var webRoot = new PhysicalFileProvider(_root);

        Assert.That(await new WebRootFiles(webRoot).OpenReadAsync("evals/guide.json"), Is.Null);
    }
}
