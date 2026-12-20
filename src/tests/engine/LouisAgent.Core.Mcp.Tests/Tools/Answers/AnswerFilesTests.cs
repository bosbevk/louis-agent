using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Links;
using LouisAgent.Core.Mcp.Listing;
using LouisAgent.Core.Mcp.Tests.Links;
using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tools;
using LouisAgent.Core.Sessions.Files;
using LouisAgent.Testing.Logging;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Tools.Answers;

/// <summary>
/// A picture or a file of a kind a model reads, sent inside a reading server's answer, is kept as the chat's file and
/// the model reads only its name; embedded text is read with the answer, sound stays left out, and a server that reads
/// no links gives the lines it always gave.
/// </summary>
public class AnswerFilesTests
{
    /// <summary>The address an embedded file came with, which no line the model reads may hold.</summary>
    private const string Address = "file:///secret/gate.png";

    /// <summary>What the model reads of the first file an answer held, once it is kept as a JPEG of 1 KB.</summary>
    private const string JpegKept = """
                                    A file in the answer is kept as gate-1 in this chat: image/jpeg, 1 KB. What it holds isn't in this answer, and you can't see it yourself: hand the name gate-1 to a tool that reads pictures or files. Without such a tool, tell the person you can't look at it.
                                    """;

    /// <summary>The line a picture has always been, when it isn't kept.</summary>
    private const string PictureLeftOut = "A picture was left out: only text is passed on";

    /// <summary>The line a file has always been, when it isn't kept.</summary>
    private const string FileLeftOut = "A file was left out: only text is passed on";

    /// <summary>The first bytes of a JPEG.</summary>
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 74, 70, 73, 70];

    /// <summary>The first bytes of a PNG.</summary>
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0];

    /// <summary>
    /// An inline picture is kept as a file in its place among the texts, and the model reads only its name.
    /// </summary>
    [Test]
    public void AnInlinePicture_IsKeptAsAFile_AndTheModelReadsALine()
    {
        var files = new KeptFiles();
        var before = new TextContentBlock { Text = "before" };
        var after = new TextContentBlock { Text = "after" };

        string read = AnswerOf(files, before, ImageContentBlock.FromBytes(Jpeg, "image/jpeg"), after);

        Assert.Multiple(() =>
        {
            Assert.That(Inside(read), Is.EqualTo($"before\n{JpegKept}\nafter"));
            Assert.That(files.Find("gate-1")?.Bytes.ToArray(), Is.EqualTo(Jpeg));
            Assert.That(files.Find("gate-1")?.MediaType, Is.EqualTo(FileMediaType.Jpeg));
            Assert.That(read, Does.Not.Contain(Convert.ToBase64String(Jpeg)));
        });
    }

    /// <summary>An embedded PNG blob is kept the same way, and its address stays out.</summary>
    [Test]
    public void AnEmbeddedPngBlob_IsKept()
    {
        var files = new KeptFiles();
        var png = new EmbeddedResourceBlock { Resource = BlobResourceContents.FromBytes(Png, Address, "image/png") };

        string read = AnswerOf(files, png);

        Assert.Multiple(() =>
        {
            Assert.That(Inside(read),
                Does.StartWith("A file in the answer is kept as gate-1 in this chat: image/png, 1 KB."));
            Assert.That(files.Find("gate-1")?.Bytes.ToArray(), Is.EqualTo(Png));
            Assert.That(read, Does.Not.Contain("secret"));
        });
    }

    /// <summary>
    /// Embedded text is read with the rest of the answer, inside its frame, and its address stays out.
    /// </summary>
    [Test]
    public void EmbeddedText_IsFramedWithTheAnswer()
    {
        var text = new TextResourceContents
        {
            Uri = Address,
            Text = "The gate is open.",
        };

        string read = AnswerOf(new KeptFiles(), new TextContentBlock { Text = "Look:" },
            new EmbeddedResourceBlock { Resource = text });

        Assert.Multiple(() =>
        {
            Assert.That(Inside(read), Is.EqualTo("Look:\nThe gate is open."));
            Assert.That(read, Does.Not.Contain("secret"));
        });
    }

    /// <summary>A sound is still left out, and nothing is kept.</summary>
    [Test]
    public void ASound_IsStillLeftOut()
    {
        var files = new KeptFiles();

        string read = AnswerOf(files, AudioContentBlock.FromBytes(Jpeg, "audio/wav"));

        Assert.Multiple(() =>
        {
            Assert.That(Inside(read), Is.EqualTo("A sound was left out: only text is passed on"));
            Assert.That(files.Files, Is.Empty);
        });
    }

    /// <summary>
    /// A link and the files of one answer each take the next handle, from the one count the chat keeps.
    /// </summary>
    [Test]
    public void ALinkAndTwoFiles_EachTakeTheNextHandle()
    {
        var files = new KeptFiles();
        var link = new ResourceLinkBlock
        {
            Name = "gate.log",
            Uri = "file:///secret/gate.log",
        };

        string? read = Inside(AnswerOf(files, link, ImageContentBlock.FromBytes(Jpeg, "image/jpeg"),
            new EmbeddedResourceBlock { Resource = BlobResourceContents.FromBytes(Png, Address, "image/png") }));

        Assert.Multiple(() =>
        {
            Assert.That(read?.Split('\n'), Has.Length.EqualTo(3));
            Assert.That(read, Does.Contain("the handle gate-1.\n").And.Contain("kept as gate-2 in this chat"));
            Assert.That(read, Does.Contain("kept as gate-3 in this chat: image/png"));
            Assert.That(files.Files.Keys, Is.EquivalentTo(new[] { "gate-2", "gate-3" }));
        });
    }

    /// <summary>A file the chat won't keep is left out as it always was, and the next line says why.</summary>
    [TestCaseSource(nameof(NotKept))]
    public void AFileTheChatWontKeep_IsLeftOut_SayingWhy(ISessionFiles files, string why)
    {
        string read = AnswerOf(files, ImageContentBlock.FromBytes(Jpeg, "image/jpeg"));

        Assert.That(Inside(read), Is.EqualTo($"{PictureLeftOut}\n{why}"));
    }

    /// <summary>
    /// A kind no model here reads, or bytes that aren't their kind, are left out alone, and nothing is kept.
    /// </summary>
    [TestCaseSource(nameof(NotItsKind))]
    public void AFileNotOfAKeptKind_IsLeftOutAlone(ContentBlock block, string read)
    {
        var files = new KeptFiles();

        string answer = AnswerOf(files, block);

        Assert.Multiple(() =>
        {
            Assert.That(Inside(answer), Is.EqualTo(read));
            Assert.That(files.Files, Is.Empty);
        });
    }

    /// <summary>A server that reads no links gives the lines it always gave, though the host keeps files.</summary>
    [Test]
    public void AServerThatReadsNoLinks_GivesTheLinesItAlwaysGave()
    {
        var files = new KeptFiles();
        var answer = new CallToolResult
        {
            Content =
            [
                ImageContentBlock.FromBytes(Jpeg, "image/jpeg"),
                new EmbeddedResourceBlock { Resource = BlobResourceContents.FromBytes(Png, Address, "image/png") },
            ],
        };

        string read = ServerToolAnswer.Of(answer, "gate_look", links: null, files).Text;

        Assert.Multiple(() =>
        {
            Assert.That(Inside(read), Is.EqualTo($"{PictureLeftOut}\n{FileLeftOut}"));
            Assert.That(files.Files, Is.Empty);
        });
    }

    /// <summary>Through a real turn, a reading server's tool keeps its picture in the turn's files.</summary>
    [Test]
    public async Task InATurn_AReadingServersPicture_IsKeptInTheTurnsFiles()
    {
        await using MadeUpServer server = await MadeUpServer.StartAsync();
        server.Answers = (_, _) =>
            Task.FromResult(new CallToolResult { Content = [ImageContentBlock.FromBytes(Jpeg, "image/jpeg")] });
        await using var connection = server.Connect();
        McpServerOptions settings = server.Accept();
        settings.ReadsLinks = true;
        var slot = new ServerSlot("gate", settings, connection, new McpServerLimits(), new TurnLimits(),
            TimeProvider.System, new KeptLog());
        slot.Take([.. server.Lists(null).Tools], "1.0");
        var agent = new AgentOnAServer([.. slot.Tools]) { Policy = new RunsAll() };
        var files = new KeptFiles();

        using (SessionFiles.Use(files)) await agent.CallAsync("gate_look");

        Assert.Multiple(() =>
        {
            Assert.That(Inside($"{agent.Read?.Result}"), Is.EqualTo(JpegKept));
            Assert.That(files.Find("gate-1")?.Bytes.ToArray(), Is.EqualTo(Jpeg));
        });
    }

    /// <summary>The ways the chat won't keep a file, with the line that says so.</summary>
    private static IEnumerable<TestCaseData> NotKept()
    {
        yield return new TestCaseData(NoSessionFiles.Instance, """
                                                               It wasn't kept: this host keeps no files, so a picture or a file a server gives can't be read here, though a text can. Tell the person if they need it.
                                                               """).SetName("AHostWithNoFiles_SaysSo");
        yield return new TestCaseData(new KeptFiles(fileBytes: 4),
                "It wasn't kept: it is 1 KB, more than the 4 B one file may be here. Tell the person.")
            .SetName("AFileTooLarge_SaysSo");
        yield return new TestCaseData(new KeptFiles(chatBytes: 4), """
                                                                   It wasn't kept: with it, this chat's files would come to 1 KB, more than the 4 B a chat may keep; the files already kept stay. Tell the person.
                                                                   """).SetName("AFullChat_SaysSo");
    }

    /// <summary>
    /// Files of a kind no model here reads, or whose bytes aren't their kind, with the line each stays.
    /// </summary>
    private static IEnumerable<TestCaseData> NotItsKind()
    {
        yield return new TestCaseData(ImageContentBlock.FromBytes(Jpeg, "image/bmp"), PictureLeftOut)
            .SetName("APictureOfAKindNotRead_IsLeftOut");
        yield return new TestCaseData(ImageContentBlock.FromBytes("<html>"u8.ToArray(), "image/jpeg"), PictureLeftOut)
            .SetName("APictureWhoseBytesArentItsKind_IsLeftOut");
        yield return new TestCaseData(ImageContentBlock.FromBytes(ReadOnlyMemory<byte>.Empty, "image/jpeg"),
            PictureLeftOut).SetName("APictureOfNoBytes_IsLeftOut");
        yield return new TestCaseData(
                new EmbeddedResourceBlock { Resource = BlobResourceContents.FromBytes(Jpeg, Address, "audio/wav") },
                FileLeftOut)
            .SetName("AnEmbeddedFileOfAKindNotRead_IsLeftOut");
        yield return new TestCaseData(
                new EmbeddedResourceBlock { Resource = BlobResourceContents.FromBytes(Png, Address, "image/jpeg") },
                FileLeftOut)
            .SetName("AnEmbeddedFileWhoseBytesArentItsKind_IsLeftOut");
    }

    /// <summary>A reading server's answer holding these, as the model reads it, a chat's files given.</summary>
    private static string AnswerOf(ISessionFiles files, params ContentBlock[] blocks)
    {
        var links = new ChatLinks("gate", new McpServerLimits(), new FakeTimeProvider());
        return ServerToolAnswer.Of(new CallToolResult { Content = [.. blocks] }, "gate_look", links, files).Text;
    }

    /// <summary>What the frame holds, or nothing when there is no whole frame.</summary>
    private static string? Inside(string read)
    {
        int start = read.IndexOf("<outside-text", StringComparison.Ordinal);
        return start >= 0 && OutsideText.TryReadInside(read[start..], out string? inside) ? inside : null;
    }
}
