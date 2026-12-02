using LouisAgent.Abstractions.Measures;

namespace LouisAgent.Core.Tests.Abstractions.Measures;

/// <summary>
/// A size is written in the largest 1024-based unit it fills exactly to two decimals, and in bytes when none does, so
/// a limit the model reads is never rounder than the one enforced.
/// </summary>
public class ByteSizeTests
{
    /// <summary>Each size in the unit that holds it exactly, its number written the invariant way.</summary>
    [TestCase(5L * 1024 * 1024, "5 MB")]
    [TestCase(1_572_864L, "1.5 MB")]
    [TestCase(1_310_720L, "1.25 MB")]
    [TestCase(524_288L, "512 KB")]
    [TestCase(1024L, "1 KB")]
    [TestCase(2L * 1024 * 1024 * 1024, "2 GB")]
    [TestCase(1023L, "1,023 B")]
    [TestCase(1L, "1 B")]
    public void ASize_IsWrittenInTheLargestUnitThatHoldsItExactly(long bytes, string written) =>
        Assert.That(new ByteSize(bytes).Text, Is.EqualTo(written));

    /// <summary>A size no unit holds to two decimals is written in bytes, never rounded.</summary>
    [TestCase(5_000_000L, "5,000,000 B")]
    [TestCase(1_048_577L, "1,048,577 B")]
    public void ASizeNoUnitHoldsExactly_IsWrittenInBytes(long bytes, string written) =>
        Assert.That(new ByteSize(bytes).Text, Is.EqualTo(written));

    /// <summary>
    /// A size measured, a file's or an upload's, is said about, rounded up: whole kilobytes under a megabyte, and
    /// megabytes to one place from one, so a size just over a limit never reads as the limit.
    /// </summary>
    [TestCase(1L, "1 KB")]
    [TestCase(1_500L, "2 KB")]
    [TestCase(900L * 1024, "900 KB")]
    [TestCase(1_048_576L, "1.0 MB")]
    [TestCase(20L * 1_048_576 + 1, "20.1 MB")]
    [TestCase(21_915_238L, "20.9 MB")]
    public void AMeasuredSize_IsSaidAbout(long bytes, string written) =>
        Assert.That(new ByteSize(bytes).About, Is.EqualTo(written));

    /// <summary>The largest size a setting can hold is written too, without overflowing.</summary>
    [Test]
    public void TheLargestSize_IsWrittenWithoutOverflowing() =>
        Assert.That(new ByteSize(long.MaxValue).Text, Is.EqualTo("9,223,372,036,854,775,807 B"));
}
