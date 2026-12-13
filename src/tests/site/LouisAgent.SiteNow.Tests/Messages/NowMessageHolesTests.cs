using LouisAgent.SiteNow.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.SiteNow.Tests.Messages;

/// <summary>
/// Every message of the /now reader with holes in its text names the record that fills them, and the record's
/// properties are exactly those holes, so a misspelt hole fails here rather than in the host's log (ADR 0119).
/// </summary>
public class NowMessageHolesTests
{
    /// <summary>Each of the reader's texts with holes has a matching record.</summary>
    [Test]
    public void EveryMessageWithHoles_NamesItsRecord() =>
        Assert.That(MessageHoles.FindProblems([typeof(NowLogMessage), typeof(NowErrorMessage), typeof(NowUserText)]),
            Is.Empty);
}
