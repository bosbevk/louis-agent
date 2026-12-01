using LouisAgent.SiteNow.Reading;

namespace LouisAgent.SiteNow.Tests.Reading;

/// <summary>
/// An id knows its own children, one level down: F169.7 is F169's child, while F169.7.1 is a part of F169 but its
/// child's child, and F1690 has nothing to do with F169.
/// </summary>
public class ItemIdTests
{
    /// <summary>Only a part one level down is a child.</summary>
    [TestCase("F169", "F169.7", true)]
    [TestCase("F106", "F106.3", true)]
    [TestCase("F106", "F106.3.3", false)]
    [TestCase("F169", "F169", false)]
    [TestCase("F169", "F1690", false)]
    [TestCase("F16", "F169.7", false)]
    public void AChild_IsAPartOneLevelDown(string parent, string other, bool isChild) =>
        Assert.That(new ItemId(parent).HasChild(new ItemId(other)), Is.EqualTo(isChild));
}
