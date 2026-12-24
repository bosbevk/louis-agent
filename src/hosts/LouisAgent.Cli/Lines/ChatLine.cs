namespace LouisAgent.Cli.Lines;

/// <summary>A line you gave the chat, which may still wait for its place on the screen.</summary>
public sealed class ChatLine
{
    /// <summary>Where it waits, or has waited.</summary>
    private readonly ILinePlace _place;

    /// <summary>A line on its way to this place.</summary>
    internal ChatLine(ILinePlace place) => _place = place;

    /// <summary>
    /// Has the line say this, after all that waits already, for as long as it still waits itself. It says no when the
    /// line waits no longer, and then nothing is changed.
    /// </summary>
    /// <param name="text">What the line says now.</param>
    public bool TryReplace(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _place.TryReplace(this, text);
    }
}
