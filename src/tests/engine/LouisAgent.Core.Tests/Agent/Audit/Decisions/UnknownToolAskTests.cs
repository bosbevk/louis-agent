using System.Security.Cryptography;
using System.Text;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Agent.Audit.Decisions.AskingChat;

namespace LouisAgent.Core.Tests.Agent.Audit.Decisions;

/// <summary>
/// A call to a name no tool has, asked about beside one that needs approval, is on the record before the person is
/// shown it, as every request is: its name readable when it has a tool name's shape and hashed in a field of its own
/// when not, every argument counted and hashed as a key no tool declares, under the turn's policy. Its answer is
/// written the same way, and approved, it runs nothing.
/// </summary>
public class UnknownToolAskTests
{
    /// <summary>The longest name a tool may have.</summary>
    private const int LongestName = 64;

    /// <summary>
    /// A misspelled name beside an asked call writes its own asked line before the host is shown either, its name
    /// kept as its shape allows, readable or as a hash but never both, its arguments as undeclared keys alone, under
    /// the turn's policy.
    /// </summary>
    [TestCaseSource(nameof(Names))]
    public async Task AMadeUpName_IsWrittenAsAsked_BeforeTheHostIsShownIt(string name, bool readable, bool streamed)
    {
        var made = new FunctionCallContent("c2", name,
            new Dictionary<string, object?>
            {
                ["note"] = "hello",
                ["loud"] = true
            });
        var chat = new AskingChat(Calls(Send("c1"), made), Done());

        await chat.SayAsync("send it twice", streamed);

        AuditEvent.Decision? line = chat.AskedFor("c2");
        string? kept = readable ? name : null;
        string? hashed = readable ? null : chat.HashKey.Hash(Encoding.UTF8.GetBytes(name));
        Assert.That(line, Is.Not.Null, "the made-up name wasn't written as asked");
        Assert.Multiple(() =>
        {
            Assert.That(chat.ShownUnrecorded, Is.Empty, "a request was shown before its line was written");
            Assert.That((chat.AskedFor("c1")?.Tool, chat.AskedFor("c1")?.ToolHash),
                Is.EqualTo(("Send", (string?)null)));
            Assert.That((line!.Tool, line.ToolHash, line.Request), Is.EqualTo((kept, hashed, chat.RequestFor("c2"))));
            Assert.That(line.Arguments, Is.Empty, "a name no tool has declares no argument");
            Assert.That(line.Undeclared?.Count, Is.EqualTo(2));
            Assert.That(line.HashKeyId, Is.EqualTo(chat.HashKey.Id));
            Assert.That(line.Attribution.Authority, Is.EqualTo(AuditAuthority.OfPolicy(nameof(DeskPolicy))));
        });
    }

    /// <summary>
    /// A made-up name, approved, is answered by the tool loop as not found, and no call line is written for it, since
    /// nothing ran.
    /// </summary>
    [Test]
    public async Task AMadeUpName_Approved_IsNotFound_AndWritesNoCallLine()
    {
        var chat = new AskingChat(Calls(Send("c1"), Bare("c2", "Sned")), Done());
        await chat.StreamAsync("send it twice");
        chat.Answer("c1", ApprovalChoice.Approved);
        chat.Answer("c2", ApprovalChoice.Approved);

        await chat.ResumeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(chat.AskedFor("c2")?.Tool, Is.EqualTo("Sned"));
            Assert.That(chat.ResultSentFor("c2"), Does.Contain("not found"));
            Assert.That(chat.Sink.Records.Select(record => record.Tool).Distinct(), Is.EqualTo(new[] { "Send" }));
        });
    }

    /// <summary>
    /// A made-up name's answer is written as its ask was, on the engine's record: its name readable when it has a tool
    /// name's shape, else only its hash, with the key that hash is under named.
    /// </summary>
    [TestCase("Sned", true)]
    [TestCase("send note", false)]
    public async Task AMadeUpNamesAnswer_KeepsItsNameAsItsAskDid(string name, bool readable)
    {
        var chat = new AskingChat(Calls(Send("c1"), Bare("c2", name)), Done());
        await chat.StreamAsync("send it twice");
        chat.Answer("c1", ApprovalChoice.Approved);
        chat.Answer("c2", ApprovalChoice.Rejected);

        await chat.ResumeAsync();

        AuditEvent.Decision? line = chat.AnswerFor("c2");
        AuditEvent.Decision asked = chat.AskedFor("c2")!;
        string? keyId = readable ? null : chat.HashKey.Id;
        Assert.That(line, Is.Not.Null, "the made-up name's answer wasn't written");
        Assert.That((line!.Tool, line.ToolHash, line.HashKeyId), Is.EqualTo((asked.Tool, asked.ToolHash, keyId)));
    }

    /// <summary>Names of each shape, whether each is kept readable, each streamed and read whole.</summary>
    private static IEnumerable<TestCaseData> Names()
    {
        (string Name, bool Readable, string Shown)[] names =
        [
            ("Sned", true, "misspelled"),
            ("send_note-2", true, "underscore and dash"),
            (new string('a', LongestName), true, "the longest"),
            (Convert.ToHexStringLower(SHA256.HashData("Send"u8)), true, "shaped like a hash"),
            ("send note", false, "a space"),
            (new string('a', LongestName + 1), false, "too long"),
            ("sénd", false, "an accent"),
        ];
        foreach (var (name, readable, shown) in names)
            foreach (bool streamed in new[] { true, false })
                yield return new TestCaseData(name, readable, streamed)
                    .SetArgDisplayNames(shown, streamed ? "streamed" : "whole");
    }
}
