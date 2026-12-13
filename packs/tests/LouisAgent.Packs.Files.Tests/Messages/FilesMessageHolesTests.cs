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
    /// <summary>The workspace's texts and the documents' each name a record that matches their holes.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord()
    {
        Type[] messageEnums = [typeof(WorkspaceToolMessage), typeof(DocumentToolMessage)];

        Assert.That(MessageHoles.FindProblems(messageEnums), Is.Empty);
        var missing = MessageHoles.FindMissing(messageEnums);
        Assert.That(missing, Is.Empty, string.Join(Environment.NewLine, missing));
    }
}
