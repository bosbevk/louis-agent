using LouisAgent.Core.Agent.Audit.Arguments;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using static LouisAgent.Core.Tests.Agent.Audit.Arguments.AuditedCall;

namespace LouisAgent.Core.Tests.Agent.Audit.Arguments;

/// <summary>
/// One call's line, holding every way an argument is kept, pinned to ArgumentsLine.golden.json byte for byte, so a
/// change to what a line keeps shows here. Regenerate with LOUIS_UPDATE_GOLDEN=1.
/// </summary>
public class AuditArgumentsLineTests
{
    private static readonly string GoldenFile = Path.Combine(TestPaths.RepoRoot,
        "src", "tests", "engine", "LouisAgent.Core.Tests", "Agent", "Audit", "Arguments", "ArgumentsLine.golden.json");

    /// <summary>A key every run makes alike, so the line's hashes are the same each time.</summary>
    private static readonly AuditHashKey Key =
        AuditHashKey.Of(new AgentOptions { AuditHashKey = Convert.ToBase64String(new byte[32]) });

    /// <summary>
    /// A cut branch, a kept flag, a remote hashed for its URL, a hashed number and flag, a null, a text .NET can't
    /// read, a draft with its kept title, an object in its compact form and a stray key, on one line.
    /// </summary>
    [Test]
    public async Task ALineOfEveryKindOfValue_MatchesItsGolden()
    {
        string sent = """
                      {"branch":"feature/a-long-branch-name","force":true,"remote":"https://user:secret@host/repo",
                      "text":"\uD800","quiet":false,"count":3,"payload":null,"draft":{"title":"Plan","body":"private"},
                      "shape":{ "b":"é", "c":"<" },"stray":"a value"}
                      """;
        var arguments = From(sent);
        var tool = AgentCatalog.FunctionOf(typeof(NoteTools).GetMethod(nameof(NoteTools.Note))!,
            _ => new NoteTools());
        var limits = new HostLimits { AuditReadableCharacters = 12 };

        var kept = AuditArguments.Of(tool, arguments, AuditArgumentRules.Of(tool), Key, limits);
        var line = new AuditEvent.ToolCall("op-1", "call-1", "Note",
            new AuditEffect(ReadOnly: true, Destructive: false, Idempotent: false, OpenWorld: false,
                EffectSource.Declared), kept.Declared, Key.Id, AuditStage.Ended, AuditOutcome.Ran, "s-1", 1, "cli",
            AuditAttribution.Ungated, new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero))
        {
            Undeclared = kept.Undeclared
        };
        byte[] written = AuditJson.BytesOf(line);

        if (Environment.GetEnvironmentVariable("LOUIS_UPDATE_GOLDEN") == "1")
            await File.WriteAllBytesAsync(GoldenFile, written);
        Assert.That(written, Is.EqualTo(await File.ReadAllBytesAsync(GoldenFile)));
    }
}
