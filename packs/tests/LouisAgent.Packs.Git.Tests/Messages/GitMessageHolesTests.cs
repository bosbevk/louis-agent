using LouisAgent.Packs.Git.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.Packs.Git.Tests.Messages;

/// <summary>
/// Every message of the git toolset with holes in its text names the record that fills them, and the record's
/// properties are exactly those holes, so a misspelt hole fails here rather than in a chat (ADR 0119).
/// </summary>
public class GitMessageHolesTests
{
    /// <summary>Each of git's texts with holes has a matching record.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord() =>
        Assert.That(MessageHoles.FindProblems([typeof(GitToolMessage)]), Is.Empty);
}
