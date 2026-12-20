using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Choices;
using LouisAgent.Core.Mcp.Links;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Links;

/// <summary>
/// What a read of a link gives the model: a text as it came, a picture or a PDF kept as the chat's file once its first
/// bytes are what the server called it, and any other kind refused, named. None of it holds the link's address.
/// </summary>
public class LinkContentsTests
{
    /// <summary>The address the server gave, which no line may hold.</summary>
    private const string Address = "file:///secret/gate.jpg";

    /// <summary>The kinds a read keeps, as the model reads them.</summary>
    private const string Kinds = "image/jpeg, image/png, image/gif, image/webp, application/pdf";

    /// <summary>The first bytes of a JPEG.</summary>
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 74, 70, 73, 70];

    private ChatLinks _links = null!;

    /// <summary>A chat that has been given no link yet.</summary>
    [SetUp]
    public void StartAChat() => _links = new ChatLinks("gate", new McpServerLimits(), new FakeTimeProvider());

    /// <summary>
    /// Each kind a read keeps is kept as the chat's file under the link's handle, its bytes as they came.
    /// </summary>
    [TestCaseSource(nameof(EachKindRead))]
    public void AKindThatIsRead_IsKeptAsAFile_UnderTheLinksHandle(string kind, byte[] bytes)
    {
        var files = new KeptFiles();

        string words = WordsOf(files, Blob(kind, bytes));

        Assert.Multiple(() =>
        {
            Assert.That(words, Does.StartWith($"gate-1 is kept as the file gate-1 in this chat: {kind}, 1 KB. "));
            Assert.That(files.Find("gate-1")?.Bytes.ToArray(), Is.EqualTo(bytes));
            Assert.That(words, Does.Not.Contain("secret"));
        });
    }

    /// <summary>
    /// Every kind a model here reads has a pattern of first bytes, and the first bytes of a file of that kind match it.
    /// </summary>
    [TestCaseSource(nameof(EveryKind))]
    public void EveryKindAModelReads_HasAPatternItsFirstBytesMatch(FileMediaType kind)
    {
        byte[] bytes = (byte[])EachKindRead().First(read => (string)read.Arguments[0]! == kind.Wire()).Arguments[1]!;

        var file = new ServerFile(kind.Wire(), bytes);

        Assert.That(file.IsItsKind, Is.True);
    }

    /// <summary>A kind no model here reads is refused, named in the server's words, and nothing is kept.</summary>
    [TestCase("audio/wav")]
    [TestCase("image/bmp")]
    [TestCase("text/html")]
    public void AKindThatIsntRead_IsRefused_NamingIt(string kind)
    {
        var files = new KeptFiles();

        string words = WordsOf(files, Blob(kind, Jpeg));

        Assert.Multiple(() =>
        {
            Assert.That(words, Is.EqualTo($"""
                                           gate-1 is {kind}, which isn't read: only text and these kinds are, {Kinds}. Nothing was kept; tell the person if they need it.
                                           """));
            Assert.That(files.Files, Is.Empty);
        });
    }

    /// <summary>Bytes that aren't what the server called them are refused before anything could read them.</summary>
    [Test]
    public void BytesThatArentTheirKind_AreRefused_AndNothingIsKept()
    {
        var files = new KeptFiles();

        string words = WordsOf(files, Blob("image/jpeg", "<html><body>hi</body></html>"u8.ToArray()));

        Assert.Multiple(() =>
        {
            Assert.That(words, Is.EqualTo("""
                                          gate-1 was refused: gate called it image/jpeg, but its bytes aren't one, so nothing was kept and no tool may read it. Tell the person.
                                          """));
            Assert.That(files.Files, Is.Empty);
        });
    }

    /// <summary>An answer with nothing in it, or only a file of no bytes, says the server gave nothing.</summary>
    [TestCaseSource(nameof(Empty))]
    public void AnAnswerOfNothing_SaysSo(ReadResourceResult answer)
    {
        var files = new KeptFiles();

        string words = WordsOf(files, answer);

        Assert.Multiple(() =>
        {
            Assert.That(words, Is.EqualTo("gate gave nothing for gate-1: its answer held no text and no file."));
            Assert.That(files.Files, Is.Empty);
        });
    }

    /// <summary>A text comes back as it came, with the kind the server named, or that it named none.</summary>
    [TestCase("text/plain", "text/plain")]
    [TestCase(null, "not given")]
    [TestCase("text/\nplain", "text/ plain")]
    public void AText_ComesBackWithItsKind(string? kind, string read)
    {
        string words = WordsOf(new KeptFiles(), Text("The gate is open.\nNobody came.", kind));

        Assert.That(words, Is.EqualTo($"The text gate-1 links to (kind: {read}):\nThe gate is open.\nNobody came."));
    }

    /// <summary>
    /// Each thing an answer holds gets its own line: the first file takes the link's handle, and each next one a handle
    /// of its own from the chat's count, so the chat's next link gets the one after.
    /// </summary>
    [Test]
    public void EachThingInAnAnswer_GetsItsLine_AndEachFileItsOwnName()
    {
        var files = new KeptFiles();
        var answer = new ReadResourceResult
        {
            Contents =
            [
                .. Text("A note.", "text/plain").Contents, .. Blob("image/jpeg", Jpeg).Contents,
                .. Blob("image/jpeg", [.. Jpeg, 1]).Contents
            ],
        };

        string[] lines = WordsOf(files, answer).Split('\n');
        ServerLink next = _links.Keep(Address, "image/jpeg");

        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Length.EqualTo(4));
            Assert.That(lines[0], Is.EqualTo("The text gate-1 links to (kind: text/plain):"));
            Assert.That(lines[2], Does.StartWith("gate-1 is kept as the file gate-1 in this chat:"));
            Assert.That(lines[3], Does.StartWith("gate-1 is kept as the file gate-2 in this chat:"));
            Assert.That(files.Files.Keys, Is.EquivalentTo(new[] { "gate-1", "gate-2" }));
            Assert.That(next.Handle, Is.EqualTo("gate-3"));
        });
    }

    /// <summary>A host that keeps no files says so of a picture, and still gives a text.</summary>
    [Test]
    public void AHostWithoutFiles_SaysSo_AndStillGivesAText()
    {
        var answer = new ReadResourceResult
        {
            Contents = [.. Text("A note.", "text/plain").Contents, .. Blob("image/jpeg", Jpeg).Contents],
        };

        string words = WordsOf(NoSessionFiles.Instance, answer);

        Assert.That(words, Is.EqualTo("""
                                      The text gate-1 links to (kind: text/plain):
                                      A note.
                                      It wasn't kept: this host keeps no files, so a picture or a file a server gives can't be read here, though a text can. Tell the person if they need it.
                                      """));
    }

    /// <summary>
    /// A file larger than one may be is refused naming both sizes, and so is one that would fill the chat.
    /// </summary>
    [Test]
    public void AFileTheChatWontKeep_SaysWhy_AndTheFilesKeptStay()
    {
        var small = new KeptFiles(fileBytes: 4);
        var full = new KeptFiles(chatBytes: 15);
        full.TryKeep(new SessionFile("other", FileMediaType.Jpeg, Jpeg), out _);

        string tooLarge = WordsOf(small, Blob("image/jpeg", Jpeg));
        string filled = WordsOf(full, Blob("image/jpeg", Jpeg));

        Assert.Multiple(() =>
        {
            Assert.That(tooLarge, Is.EqualTo(
                "It wasn't kept: it is 1 KB, more than the 4 B one file may be here. Tell the person."));
            Assert.That(filled, Is.EqualTo("""
                                           It wasn't kept: with it, this chat's files would come to 1 KB, more than the 15 B a chat may keep; the files already kept stay. Tell the person.
                                           """));
            Assert.That(small.Files, Is.Empty);
            Assert.That(full.Files.Keys, Is.EqualTo(new[] { "other" }));
        });
    }

    /// <summary>Each kind a read keeps, with the first bytes a file of it starts with.</summary>
    private static IEnumerable<TestCaseData> EachKindRead()
    {
        yield return new TestCaseData("image/jpeg", Jpeg).SetName("AJpeg_IsKept");
        yield return new TestCaseData("image/png", new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0 })
            .SetName("APng_IsKept");
        yield return new TestCaseData("image/gif", "GIF89a;;"u8.ToArray()).SetName("AGif_IsKept");
        yield return new TestCaseData("image/gif", "GIF87a;;"u8.ToArray()).SetName("AnOlderGif_IsKept");
        yield return new TestCaseData("image/webp", "RIFF\u0001\0\0\0WEBPVP8 "u8.ToArray()).SetName("AWebp_IsKept");
        yield return new TestCaseData("application/pdf", "%PDF-1.7\n"u8.ToArray()).SetName("APdf_IsKept");
    }

    /// <summary>Each kind a model here reads.</summary>
    private static IEnumerable<FileMediaType> EveryKind() => Enum.GetValues<FileMediaType>();

    /// <summary>The answers that hold nothing a model could read.</summary>
    private static IEnumerable<TestCaseData> Empty()
    {
        yield return new TestCaseData(new ReadResourceResult { Contents = [] }).SetName("NoContents_IsNothing");
        yield return new TestCaseData(Blob("image/jpeg", [])).SetName("AFileOfNoBytes_IsNothing");
        yield return new TestCaseData(Text("", "text/plain")).SetName("AnEmptyText_IsNothing");
    }

    /// <summary>What the model reads of this answer to the chat's first link, kept into these files.</summary>
    private string WordsOf(ISessionFiles files, ReadResourceResult answer)
    {
        ServerLink link = _links.Keep(Address, "image/jpeg");
        return new LinkContents(link, _links, files).WordsOf(answer);
    }

    /// <summary>An answer of one text of this kind.</summary>
    private static ReadResourceResult Text(string text, string? kind) => new()
    {
        Contents =
        [
            new TextResourceContents
            {
                Uri = Address,
                MimeType = kind,
                Text = text,
            },
        ],
    };

    /// <summary>An answer of these bytes, called this kind.</summary>
    private static ReadResourceResult Blob(string kind, byte[] bytes) => new()
    {
        Contents = [BlobResourceContents.FromBytes(bytes, Address, kind)],
    };
}
