using LouisAgent.Choices;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Abstractions.Pricing;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Abstractions.Web.Fetching;
using LouisAgent.Abstractions.Web.Rendering;
using LouisAgent.Abstractions.Web.Search;

namespace LouisAgent.Core.Tests.Abstractions.Packs.Files;

/// <summary>
/// What a pack may ask about the session's files: a host that says nothing of files has none, and a file's type is
/// one of the five a model can read, by the name the wire gives it.
/// </summary>
public class PackContextFilesTests
{
    /// <summary>A host that says nothing of files, as every host written before them.</summary>
    private sealed class SaysNothingOfFiles : IPackContext
    {
        /// <summary>Never asked here.</summary>
        public string WorkspaceRoot => throw new NotSupportedException();

        /// <summary>No browser.</summary>
        public IWebBrowser? Browser => null;

        /// <summary>Never asked here.</summary>
        public IWebSearchProvider WebSearch => throw new NotSupportedException();

        /// <summary>Never asked here.</summary>
        public IPageRenderer Renderer => throw new NotSupportedException();

        /// <summary>No rates.</summary>
        public ICurrencyRates? CurrencyRates => null;

        /// <summary>The interpreters found on the machine.</summary>
        public ScriptInterpreters Scripts { get; } = new();

        /// <summary>Never asked here.</summary>
        public IPageFetcher NewFetcher() => throw new NotSupportedException();
    }

    /// <summary>A host that says nothing of files finds none, and forgets one without complaint.</summary>
    [Test]
    public void AHostThatSaysNothingOfFiles_FindsNone_AndForgetsWithoutComplaint()
    {
        IPackContext context = new SaysNothingOfFiles();

        Assert.Multiple(() =>
        {
            Assert.That(context.Files.Find("account.jpg"), Is.Null);
            Assert.DoesNotThrow(() => context.Files.Forget("account.jpg"));
        });
    }

    /// <summary>Each of the five types a model reads, by its wire name, reads in and writes back the same.</summary>
    [TestCase("image/jpeg", FileMediaType.Jpeg)]
    [TestCase("image/png", FileMediaType.Png)]
    [TestCase("image/gif", FileMediaType.Gif)]
    [TestCase("image/webp", FileMediaType.Webp)]
    [TestCase("application/pdf", FileMediaType.Pdf)]
    public void AFilesType_ReadsByItsWireName_AndWritesBackTheSame(string wire, FileMediaType type)
    {
        bool read = SettingChoice.TryParse(wire, out FileMediaType? parsed);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.True);
            Assert.That(parsed, Is.EqualTo(type));
            Assert.That(type.Wire(), Is.EqualTo(wire));
        });
    }

    /// <summary>
    /// No other kind is taken: not text, not a picture a model can't read, not a member's number. A member's own name
    /// is, case ignored, as every choice reads with the one parser (ADR 0024).
    /// </summary>
    [TestCase("text/plain")]
    [TestCase("image/svg+xml")]
    [TestCase("image/tiff")]
    [TestCase("4")]
    public void AnyOtherWord_IsNotAFilesType(string wire) =>
        Assert.That(SettingChoice.TryParse(wire, out FileMediaType? _), Is.False);
}
