using LouisAgent.Accounts.Operators;

namespace LouisAgent.Accounts.Tests.Operators;

/// <summary>
/// The note of a second step in a sign-in: it reads back as it was written, anything else is none, and it is fresh to
/// the last moment and not after.
/// </summary>
public class SecondStepMarkTests
{
    private static readonly DateTimeOffset Done = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The time and the passkey come back; the app's code has no passkey.</summary>
    [TestCase(null)]
    [TestCase(new byte[] { 1, 2, 255 })]
    public void AMark_ReadsBackAsItWasWritten(byte[]? passkey)
    {
        var mark = SecondStepMark.Parse(new SecondStepMark(Done, passkey).ToNote());

        Assert.That((mark?.At, mark?.Passkey), Is.EqualTo(((DateTimeOffset?)Done, passkey)));
    }

    /// <summary>No note, or one that isn't a mark, is no second step, and no error.</summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("null")]
    [TestCase("yes")]
    [TestCase("[]")]
    [TestCase("""{"at":"yesterday"}""")]
    [TestCase("""{"at":"2026-12-01T09:00:00+00:00","passkey":"***"}""")]
    public void AnythingElse_IsNoSecondStep(string? note) => Assert.That(SecondStepMark.Parse(note), Is.Null);

    /// <summary>A note that says no time was never done, so it is never fresh.</summary>
    [Test]
    public void AMarkWithoutATime_IsNeverFresh() =>
        Assert.That(SecondStepMark.Parse("{}")?.IsFresh(Done, TimeSpan.FromHours(24)), Is.Not.True);

    /// <summary>
    /// It is fresh up to and with the last moment, and not a moment later. A clock a little behind the one that wrote
    /// it changes nothing; a step that lies further ahead was never done.
    /// </summary>
    [TestCase(0, true)]
    [TestCase(3600, true)]
    [TestCase(3601, false)]
    [TestCase(-300, true)]
    [TestCase(-301, false)]
    public void AMark_IsFresh_ToTheLastMoment(int secondsLater, bool fresh) =>
        Assert.That(new SecondStepMark(Done, null).IsFresh(Done.AddSeconds(secondsLater), TimeSpan.FromHours(1)),
            Is.EqualTo(fresh));
}
