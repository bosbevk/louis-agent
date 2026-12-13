using LouisAgent.Choices;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Tests.Config.Settings;

namespace LouisAgent.Core.Tests.Config.Choices;

/// <summary>
/// The effort word a profile's <c>Thinking</c> takes: read by its wire name as the choice it is, none when empty, and a
/// word it hasn't stopping the host naming the key (ADR 0024).
/// </summary>
public class ThinkingEffortTests
{
    /// <summary>Each member travels as its lower-case word.</summary>
    [Test]
    public void EachEffort_TravelsAsItsWord() =>
        Assert.That(new[] { ThinkingEffort.Off, ThinkingEffort.Low, ThinkingEffort.Medium, ThinkingEffort.High }
                .Select(effort => effort.Wire()),
            Is.EqualTo(new[] { "off", "low", "medium", "high" }));

    /// <summary>A profile's <c>Thinking</c> is read by its word, its case ignored.</summary>
    [TestCase("off", ThinkingEffort.Off)]
    [TestCase("low", ThinkingEffort.Low)]
    [TestCase("medium", ThinkingEffort.Medium)]
    [TestCase("High", ThinkingEffort.High)]
    public void AWord_IsReadAsItsEffort(string word, ThinkingEffort expected) =>
        Assert.That(ProfileWith(word).Thinking, Is.EqualTo(expected));

    /// <summary>An empty value is none, so the provider's own effort applies.</summary>
    [Test]
    public void AnEmptyValue_IsNone() => Assert.That(ProfileWith("").Thinking, Is.Null);

    /// <summary>A number, a word the old setting took, only spaces or any other word stops the host, naming the key.</summary>
    [TestCase("1")]
    [TestCase("none")]
    [TestCase("false")]
    [TestCase("  ")]
    [TestCase("lots")]
    public void AWordThatIsNoEffort_StopsTheStart_NamingTheKey(string word) =>
        Assert.That(() => ProfileWith(word),
            Throws.Exception.With.Message.Contains("Llm:Profiles:fast:Thinking"));

    /// <summary>The profile <c>fast</c>, its alias given, with this <c>Thinking</c>.</summary>
    private static LouisAgent.Core.Config.LlmOptions ProfileWith(string thinking) =>
        BoundSettings.Llm(("Profiles:fast:Alias", "fast"), ("Profiles:fast:Thinking", thinking)).Profiles["fast"];
}
