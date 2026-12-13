using LouisAgent.Api.Messages;
using LouisAgent.Abstractions.Testing.Messages;

namespace LouisAgent.Api.Tests.Messages;

/// <summary>
/// The API's error texts are filled from named records, never anonymous objects (ADR 0119): every member whose
/// template has holes names its record, and every record matches its template.
/// </summary>
public class ApiErrorMessageHolesTests
{
    /// <summary>Every member with a hole in its template names its record, and no record is missing.</summary>
    [Test]
    public void EveryMemberWithHoles_NamesItsRecord()
    {
        var missing = MessageHoles.FindMissing([typeof(ApiErrorMessage)]);

        Assert.That(missing, Is.Empty, string.Join(Environment.NewLine, missing));
    }

    /// <summary>Every record a member names matches the holes of its template.</summary>
    [Test]
    public void EveryRecord_MatchesItsTemplate() =>
        Assert.That(MessageHoles.FindProblems([typeof(ApiErrorMessage)]), Is.Empty);
}
