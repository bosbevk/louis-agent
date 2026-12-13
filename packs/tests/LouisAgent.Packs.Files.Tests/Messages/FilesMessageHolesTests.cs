using LouisAgent.Packs.Files.Documents.Messages;
using LouisAgent.Packs.Files.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.Packs.Files.Tests.Messages;

/// <summary>
/// Every message of the files pack with holes in its text names the record that fills them, and the record's
/// properties are exactly those holes, so a misspelt hole fails here rather than in a chat (ADR 0119).
/// </summary>
public class FilesMessageHolesTests
{
    /// <summary>The workspace's texts and the documents' each have a matching holes record.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord() =>
        Assert.That(MessageHoles.FindProblems([typeof(WorkspaceToolMessage), typeof(DocumentToolMessage)]), Is.Empty);
}
