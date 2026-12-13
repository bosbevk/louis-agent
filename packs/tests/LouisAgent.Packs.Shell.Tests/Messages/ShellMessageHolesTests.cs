using LouisAgent.Packs.Shell.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.Packs.Shell.Tests.Messages;

/// <summary>
/// Every message of the shell toolset with holes in its text names the record that fills them, and the record's
/// properties are exactly those holes, so a misspelt hole fails here rather than in a chat (ADR 0119).
/// </summary>
public class ShellMessageHolesTests
{
    /// <summary>Each of the shell toolset's texts with holes names a record that matches its holes.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord()
    {
        Type[] messageEnums = [typeof(ShellToolMessage)];

        Assert.That(MessageHoles.FindProblems(messageEnums), Is.Empty);
        var missing = MessageHoles.FindMissing(messageEnums);
        Assert.That(missing, Is.Empty, string.Join(Environment.NewLine, missing));
    }
}
