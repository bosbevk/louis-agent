namespace LouisAgent.Abstractions.Tools;

/// <summary>
/// A tool class whose descriptions tell the model a limit the host sets: each named hole in a description, as
/// <c>{AsksPerTurn}</c>, is filled with the value given here, so the model reads the host's own number.
/// </summary>
/// <remarks>
/// Implemented explicitly, so its property is never taken for a tool. With the host's defaults the filled text is the
/// same as a fixed one would be, so what the model reads doesn't move unless a host changes a limit.
/// </remarks>
public interface IToolDescriptionValues
{
    /// <summary>The text for each named hole in this class's tool descriptions.</summary>
    IReadOnlyDictionary<string, string> DescriptionValues { get; }
}
