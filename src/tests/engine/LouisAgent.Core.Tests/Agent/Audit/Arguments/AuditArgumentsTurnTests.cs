using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records.Arguments;
using LouisAgent.Core.Config;
using static LouisAgent.Core.Tests.Agent.Audit.Arguments.AuditedCall;

namespace LouisAgent.Core.Tests.Agent.Audit.Arguments;

/// <summary>
/// Whose turn it is decides what a line keeps: an operator's marked values stay readable under the engine's key, and
/// a visitor's every value is hashed under the key made for the process, whatever the host configured.
/// </summary>
public class AuditArgumentsTurnTests
{
    private const string Marked = """{"branch":"main","force":true}""";

    private static readonly AuditHashKey Configured =
        AuditHashKey.Of(new AgentOptions { AuditHashKey = Convert.ToBase64String(new byte[32]) });

    /// <summary>A visitor's marked text and flag are hashed under the process key, leaving nothing readable.</summary>
    [Test]
    public async Task AVisitorsMarkedValues_AreHashed_UnderTheProcessKey()
    {
        var line = await LineOf(From(Marked), Configured, Defaults, Visitor);

        Assert.Multiple(() =>
        {
            Assert.That(line.HashKeyId, Is.EqualTo(AuditHashKey.Process.Id));
            Assert.That(line.Arguments,
                Is.EqualTo(new[]
                {
                    new AuditArgument("branch", AuditValueKind.Text, Hash: AuditHashKey.Process.Hash("main"u8),
                        Bytes: 4),
                    new AuditArgument("force", AuditValueKind.Boolean, Hash: AuditHashKey.Process.Hash("true"u8))
                }));
        });
    }

    /// <summary>An operator's marked flag is kept as its word, under the configured key.</summary>
    [Test]
    public async Task AnOperatorsMarkedFlag_IsKept_UnderTheConfiguredKey()
    {
        var line = await LineOf(From(Marked), Configured, Defaults);

        Assert.Multiple(() =>
        {
            Assert.That(line.HashKeyId, Is.EqualTo(Configured.Id).And.Not.EqualTo(AuditHashKey.Process.Id));
            Assert.That(line.Arguments[1], Is.EqualTo(new AuditArgument("force", AuditValueKind.Boolean,
                Value: "true")));
        });
    }

    /// <summary>One value hashes differently for an operator and a visitor, and alike for two visitors.</summary>
    [Test]
    public async Task OneValue_HashesApartAcrossTheRoles_AndAlikeForTwoVisitors()
    {
        var text = From("""{"text":"same"}""");

        var operatorLine = await LineOf(text, Configured, Defaults);
        var firstVisitor = await LineOf(text, Configured, Defaults, Visitor);
        var secondVisitor = await LineOf(text, Configured, Defaults, Visitor);

        Assert.Multiple(() =>
        {
            Assert.That(firstVisitor.Arguments, Is.EqualTo(secondVisitor.Arguments));
            Assert.That(firstVisitor.Arguments.Single().Hash, Is.Not.EqualTo(operatorLine.Arguments.Single().Hash));
        });
    }
}
