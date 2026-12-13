namespace LouisAgent.Core.Tests.RepeatedNames.CaughtCases;

/// <summary>
/// Turns an enum into text inside a generic type, where the enum it declares is itself generic, so the compiler
/// names it through a generic instance rather than the enum's own definition.
/// </summary>
/// <typeparam name="T">Any type; it only makes the enum below generic.</typeparam>
public static class ConstrainedInAGeneric<T>
{
    /// <summary>An enum declared in the generic type, which makes it generic too.</summary>
    public enum Tint
    {
        Warm,
        Cool
    }

    /// <summary>The tint's name, from its own ToString.</summary>
    public static string NameOf(Tint tint) => tint.ToString();
}
