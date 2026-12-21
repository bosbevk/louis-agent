using LouisAgent.Abstractions.Testing.Messages;
using LouisAgent.Core.Mcp.Messages;

namespace LouisAgent.Core.Mcp.Tests;

/// <summary>
/// Every message of the servers' project has its text, well-formed holes, and a holes record that matches.
/// </summary>
public class McpServersMessagesTests
{
    /// <summary>The project's message enums.</summary>
    private static readonly Type[] MessageEnums =
    [
        typeof(McpServersErrorMessage), typeof(McpServersLogMessage), typeof(McpServersToolMessage),
        typeof(McpCredentialsErrorMessage)
    ];

    /// <summary>Every member has its text.</summary>
    [Test]
    public void EveryMember_HasATemplate() => Assert.That(MessageTemplates.FindAbsent(MessageEnums), Is.Empty);

    /// <summary>Every brace belongs to a named hole.</summary>
    [Test]
    public void EveryTemplate_HasOnlyWellFormedNamedHoles() =>
        Assert.That(MessageTemplates.FindMalformed(MessageEnums), Is.Empty);

    /// <summary>Each holes record has the properties its template's holes name.</summary>
    [Test]
    public void EveryHolesRecord_MatchesItsTemplate() =>
        Assert.That(MessageHoles.FindProblems(MessageEnums), Is.Empty);

    /// <summary>Each member whose template has holes names its record.</summary>
    [Test]
    public void EveryMemberWithHoles_NamesItsRecord() =>
        Assert.That(MessageHoles.FindMissing(MessageEnums), Is.Empty);
}
