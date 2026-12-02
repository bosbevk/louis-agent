using System.Text.Json;
using LouisAgent.Acp.Config;
using LouisAgent.Acp.Paths;
using LouisAgent.Acp.Prompting;

namespace LouisAgent.Acp.Tests.Prompting;

/// <summary>
/// The model's prompt from the ACP content blocks: text as it is, an embedded resource inlined, a file the user
/// attached read from disk and cut at the host's length, the file merely open in the IDE left out, and one that isn't
/// mounted reported, never guessed.
/// </summary>
public class PromptBuilderTests
{
    private string _tmp = null!;
    private PromptBuilder _builder = null!;

    /// <summary>A folder with a short note and a file of 100,010 characters, and a builder on today's limits.</summary>
    [SetUp]
    public void SetUp()
    {
        _tmp = Directory.CreateTempSubdirectory("acp-prompt-").FullName.Replace('\\', '/');
        File.WriteAllText(Path.Combine(_tmp, "notes.md"), "Melktert on Sunday.");
        File.WriteAllText(Path.Combine(_tmp, "big.txt"), new string('x', 100_010));
        _builder = Builder(new AcpLimits());
    }

    /// <summary>Deletes the folder.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_tmp, recursive: true);

    /// <summary>Text blocks are joined, and an embedded resource is inlined as an attached file.</summary>
    [Test]
    public void TextBlocks_AreJoined_AnEmbeddedResourceInlined()
    {
        const string blocks = """
                              [{"type":"text","text":"Look:"},
                               {"type":"resource","resource":{"uri":"file:///x/a.cs","text":"class A;"}},
                               {"type":"text","text":"Thanks."}]
                              """;

        string prompt = _builder.Build(Params(blocks));

        Assert.That(prompt, Is.EqualTo("Look:\n\n[Attached file: a.cs]\n```\nclass A;\n```\n\nThanks."));
    }

    /// <summary>A file the user attached is read; the one only open in the IDE is not.</summary>
    [Test]
    public void AnAttachedFile_IsRead_TheOneOpenInTheIde_IsNot()
    {
        string prompt = _builder.Build(Params($"[{Link("notes.md")},{Link("Open.cs", "File opened in the IDE")}]"));

        Assert.That(prompt, Is.EqualTo($"[Attached file: notes.md ({_tmp}/notes.md)]\n```\nMelktert on Sunday.\n```"));
    }

    /// <summary>An attachment past today's 100,000 characters is cut there, and says so.</summary>
    [Test]
    public void ALargeAttachment_IsCapped_AndSaysSo()
    {
        string prompt = _builder.Build(Params($"[{Link("big.txt")}]"));

        Assert.That(prompt, Does.Contain($"{new string('x', 100_000)}\n```"));
        Assert.That(prompt, Does.EndWith("[Attachment truncated: showing 100,000 of 100,010 chars]"));
    }

    /// <summary>An attachment is cut at the length the host set, not at today's.</summary>
    [Test]
    public void AnAttachment_IsCutAtTheHostsLength()
    {
        var builder = Builder(new AcpLimits { AttachmentCharacters = 5 });

        string prompt = builder.Build(Params($"[{Link("big.txt")}]"));

        Assert.That(prompt, Does.Contain("xxxxx\n```").And.Not.Contain("xxxxxx"));
        Assert.That(prompt, Does.EndWith("[Attachment truncated: showing 5 of 100,010 chars]"));
    }

    /// <summary>A file outside every mounted folder is reported, and never guessed at.</summary>
    [Test]
    public void AFileThatIsntMounted_IsReported_NeverGuessed()
    {
        const string link = """
                            [{"type":"resource_link","uri":"file:///C:/nowhere/secret.txt","name":"secret.txt"}]
                            """;

        string prompt = _builder.Build(Params(link));

        Assert.That(prompt, Is.EqualTo("""
                                       [Attached file: secret.txt could not be read - it is not inside a folder mounted into the agent (file:///C:/nowhere/secret.txt)]
                                       """));
    }

    /// <summary>A prompt with no blocks is empty.</summary>
    [Test]
    public void NoPromptBlocks_IsEmpty() =>
        Assert.That(_builder.Build(Params("[]")), Is.Empty);

    /// <summary>The first file link is the active file, its path unescaped; with none there is none.</summary>
    [Test]
    public void TheFirstFileLink_IsTheActiveFile_Unescaped()
    {
        const string blocks = """
                              [{"type":"text","text":"hi"},
                               {"type":"resource_link","uri":"file:///C:/My%20Code/App.cs","name":"App.cs"}]
                              """;

        var parameters = Params(blocks);

        Assert.That(PromptBuilder.ResourceLinkPath(parameters), Is.EqualTo("C:/My Code/App.cs"));
        Assert.That(PromptBuilder.ResourceLinkPath(Params("[]")), Is.Null);
    }

    /// <summary>A builder with no folders mounted, on the limits given.</summary>
    private static PromptBuilder Builder(AcpLimits limits) => new(new ContainerPaths(() => null, []), limits);

    /// <summary>A prompt request's parameters holding the blocks given.</summary>
    private static JsonElement Params(string promptJson) =>
        JsonDocument.Parse($$"""{"sessionId":"s","prompt":{{promptJson}}}""").RootElement;

    /// <summary>A link to a file in the test's folder, with the description Rider gives it, if any.</summary>
    private string Link(string name, string? description = null)
    {
        string described = description is null ? "" : $$""","description":"{{description}}" """;
        return $$"""{"type":"resource_link","uri":"file:///{{_tmp}}/{{name}}","name":"{{name}}"{{described}}}""";
    }
}
