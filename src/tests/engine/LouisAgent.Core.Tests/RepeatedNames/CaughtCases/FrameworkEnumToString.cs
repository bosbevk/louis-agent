namespace LouisAgent.Core.Tests.RepeatedNames.CaughtCases;

/// <summary>
/// Turns a .NET enum and a number into text, which the scan must let pass: neither is an enum of ours.
/// </summary>
public static class FrameworkEnumToString
{
    /// <summary>The day's name, from .NET's own enum.</summary>
    public static string NameOf(DayOfWeek day) => day.ToString();

    /// <summary>The number as text, which isn't an enum at all.</summary>
    public static string NameOf(int number) => number.ToString();
}
