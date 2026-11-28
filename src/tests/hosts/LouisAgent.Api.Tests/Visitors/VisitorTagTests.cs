using LouisAgent.Api.Visitors;

namespace LouisAgent.Api.Tests.Visitors;

/// <summary>
/// A visitor's tag is the same all day for one address, changes the next day and with another key, never shows the
/// address, and isn't made without a key.
/// </summary>
public class VisitorTagTests
{
    private const string Key = "a-secret-only-the-host-knows";
    private const string Address = "203.0.113.7";
    private static readonly DateTimeOffset Morning = new(2026, 11, 27, 6, 0, 0, TimeSpan.Zero);

    /// <summary>One address keeps one tag through the UTC day.</summary>
    [Test]
    public void OneAddress_KeepsOneTagAllDay() =>
        Assert.That(VisitorTag.Of(Key, Address, Morning.AddHours(17)),
            Is.EqualTo(VisitorTag.Of(Key, Address, Morning)));

    /// <summary>The next day, another address or another key gives another tag.</summary>
    [Test]
    public void AnotherDayAddressOrKey_GivesAnotherTag()
    {
        string? tag = VisitorTag.Of(Key, Address, Morning);

        Assert.Multiple(() =>
        {
            Assert.That(tag, Is.Not.Null);
            Assert.That(VisitorTag.Of(Key, Address, Morning.AddDays(1)), Is.Not.EqualTo(tag));
            Assert.That(VisitorTag.Of(Key, "203.0.113.8", Morning), Is.Not.EqualTo(tag));
            Assert.That(VisitorTag.Of("another-key", Address, Morning), Is.Not.EqualTo(tag));
        });
    }

    /// <summary>The tag is 64 hex characters, an HMAC-SHA256, and holds nothing of the address.</summary>
    [Test]
    public void TheTag_IsAHashThatShowsNoAddress()
    {
        string? tag = VisitorTag.Of(Key, Address, Morning);

        Assert.That(tag, Does.Match("^[0-9a-f]{64}$"));
        Assert.That(tag, Does.Not.Contain("203"));
    }

    /// <summary>With no key, no tag is made, so a host can't keep a hash anyone could reverse.</summary>
    [TestCase(null)]
    [TestCase("")]
    public void NoKey_MakesNoTag(string? key) => Assert.That(VisitorTag.Of(key, Address, Morning), Is.Null);
}
