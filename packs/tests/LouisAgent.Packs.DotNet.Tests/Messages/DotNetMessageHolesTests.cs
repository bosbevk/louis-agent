using LouisAgent.Packs.DotNet.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.Packs.DotNet.Tests.Messages;

/// <summary>
/// Every message of the .NET toolset with holes in its text names the record that fills them, and the record's
/// properties are exactly those holes, so a misspelt hole fails here rather than in a chat (ADR 0119).
/// </summary>
public class DotNetMessageHolesTests
{
    /// <summary>Each of the .NET toolset's texts with holes has a matching record.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord() =>
        Assert.That(MessageHoles.FindProblems([typeof(DotNetToolMessage)]), Is.Empty);
}
