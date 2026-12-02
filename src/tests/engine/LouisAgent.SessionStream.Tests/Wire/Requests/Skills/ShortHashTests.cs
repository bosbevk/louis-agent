using LouisAgent.SessionStream.Wire.Requests.Skills;

namespace LouisAgent.SessionStream.Tests.Wire.Requests.Skills;

/// <summary>
/// The short form of a draft's hash is the part a person reads on the card and types after /approve: its first 8
/// characters, the same on every side.
/// </summary>
public class ShortHashTests
{
    /// <summary>A whole hash shortens to its first 8 characters.</summary>
    [Test]
    public void AWholeHash_IsItsFirstEight() =>
        Assert.That(ShortHash.Of("4c0e81fb65e0f2de515aa9706ed7df77"), Is.EqualTo("4c0e81fb"));

    /// <summary>A hash shorter than the short form is shown whole, never refused as it is drawn.</summary>
    [Test]
    public void AShorterHash_IsItself() => Assert.That(ShortHash.Of("4c0e"), Is.EqualTo("4c0e"));

    /// <summary>The fewest characters a person types, so a prefix too short to name one version is refused.</summary>
    [Test]
    public void TheLength_IsEight() => Assert.That(ShortHash.Length, Is.EqualTo(8));
}
