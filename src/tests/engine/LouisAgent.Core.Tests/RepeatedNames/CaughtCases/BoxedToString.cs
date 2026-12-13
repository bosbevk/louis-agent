namespace LouisAgent.Core.Tests.RepeatedNames.CaughtCases;

/// <summary>
/// Turns a shade into text through the object it is boxed into, which the scan must catch, and hands it boxed to
/// another type's method named ToString, which the scan doesn't read as Object's or Enum's.
/// </summary>
public static class BoxedToString
{
    // The cast is the case itself: it makes the compiler box the shade before calling Object's ToString.
    // ReSharper disable once RedundantCast
    /// <summary>The shade's name, read after boxing it.</summary>
    public static string NameOf(Shade shade) => ((object)shade).ToString()!;

    /// <summary>The shade's name from Convert, a ToString that belongs to neither Object nor Enum.</summary>
    public static string Converted(Shade shade) => Convert.ToString(shade)!;
}
