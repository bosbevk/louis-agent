namespace LouisAgent.Core.Tests.RepeatedNames.CaughtCases;

/// <summary>Turns a shade into text the plain way, which the compiler writes as a constrained call.</summary>
public static class ConstrainedToString
{
    /// <summary>The shade's name, from its own ToString.</summary>
    public static string NameOf(Shade shade) => shade.ToString();
}
