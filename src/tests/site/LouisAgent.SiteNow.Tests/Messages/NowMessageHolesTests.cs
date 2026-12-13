using LouisAgent.SiteNow.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.SiteNow.Tests.Messages;

/// <summary>
/// Every message of the /now reader with holes in its text names the record that fills them, and the record's
/// properties are exactly those holes, so a misspelt hole fails here rather than in the host's log (ADR 0119).
/// </summary>
public class NowMessageHolesTests
{
    /// <summary>Each of the reader's texts with holes names a record that matches its holes.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord()
    {
        Type[] messageEnums = [typeof(NowLogMessage), typeof(NowErrorMessage), typeof(NowUserText)];

        Assert.That(MessageHoles.FindProblems(messageEnums), Is.Empty);
        var missing = MessageHoles.FindMissing(messageEnums);
        Assert.That(missing, Is.Empty, string.Join(Environment.NewLine, missing));
    }
}
