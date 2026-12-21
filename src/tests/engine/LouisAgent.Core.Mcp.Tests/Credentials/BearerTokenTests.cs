using System.Globalization;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Credentials;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Core.Mcp.Tests.Credentials;

/// <summary>
/// A token's text never shows, however it is printed: on its own, in a text, in a message's hole or as JSON. Only the
/// framework reads it, to put it in a request's header.
/// </summary>
public class BearerTokenTests
{
    /// <summary>A text no other part of a test would hold, so finding it anywhere is a leak.</summary>
    private const string Seeded = "seeded-token-7f3a";

    /// <summary>The holes of <see cref="SampleMessage.Sent"/>.</summary>
    private sealed record SentHoles(BearerToken Token);

    /// <summary>A message with a hole a token might be put in by mistake.</summary>
    private enum SampleMessage
    {
        [Description("Sent {Token}.")]
        [Holes(typeof(SentHoles))]
        Sent,
    }

    /// <summary>The token printed on its own holds no text of it.</summary>
    [Test]
    public void AToken_PrintedOnItsOwn_ShowsNothingOfIt() =>
        Assert.That(new BearerToken(Seeded).ToString(), Does.Not.Contain(Seeded));

    /// <summary>A token with no text at all is refused as it is made, not when it is sent.</summary>
    [Test]
    public void AToken_WithNoText_IsRefused() =>
        Assert.That(() => new BearerToken(null!), Throws.TypeOf<ArgumentNullException>());

    /// <summary>The token in a text built around it holds no text of it.</summary>
    [Test]
    public void AToken_InAText_ShowsNothingOfIt()
    {
        var token = new BearerToken(Seeded);

        string text = string.Create(CultureInfo.InvariantCulture, $"Bearer {token}");

        Assert.That(text, Does.Not.Contain(Seeded));
    }

    /// <summary>The token in a message's hole holds no text of it.</summary>
    [Test]
    public void AToken_InAMessagesHole_ShowsNothingOfIt()
    {
        var sent = new SentHoles(new BearerToken(Seeded));

        Assert.That(MessageText.Format(SampleMessage.Sent, sent), Does.Not.Contain(Seeded));
    }

    /// <summary>
    /// The token written as JSON, as a log that writes out what it is given would, holds no text of it.
    /// </summary>
    [Test]
    public void AToken_WrittenAsJson_ShowsNothingOfIt() =>
        Assert.That(JsonSerializer.Serialize(new BearerToken(Seeded)), Does.Not.Contain(Seeded));

    /// <summary>
    /// A header carries a token only as some text of ASCII's visible characters: never an empty one, a space, a line
    /// break, a tab or a letter outside ASCII.
    /// </summary>
    [TestCase("", false)]
    [TestCase(" ", false)]
    [TestCase("seeded token", false)]
    [TestCase("seeded\r\ntoken", false)]
    [TestCase("seeded\ttoken", false)]
    [TestCase("seededé", false)]
    [TestCase("eyJhbGciOi.J9-_~+/=", true)]
    public void AToken_FitsAHeader_OnlyAsVisibleAscii(string text, bool fits) =>
        Assert.That(new BearerToken(text).FitsAHeader, Is.EqualTo(fits));

    /// <summary>The framework still reads the text it was given, to send it.</summary>
    [Test]
    public void TheFramework_ReadsTheTextItWasGiven() =>
        Assert.That(new BearerToken(Seeded).Value, Is.EqualTo(Seeded));
}
