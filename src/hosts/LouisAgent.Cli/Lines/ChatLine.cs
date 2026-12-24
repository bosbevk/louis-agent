namespace LouisAgent.Cli.Lines;

/// <summary>A line you gave the chat, which may still wait for its place on the screen.</summary>
public sealed class ChatLine
{
    /// <summary>Where it waits, or has waited.</summary>
    private readonly ILinePlace _place;

    /// <summary>A line on its way to this place.</summary>
    internal ChatLine(ILinePlace place) => _place = place;

    /// <summary>
    /// Puts this text in the place of one that still waits, so only the new one is shown. It says no when the line
    /// waits no longer, and then nothing is changed.
    /// </summary>
    /// <remarks>
    /// The line then comes after all that waits already, since it tells of something newer. When two threads replace
    /// it at once the later text is the one that is shown.
    /// </remarks>
    /// <param name="text">What the line says now.</param>
    public bool TryReplace(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _place.TryReplace(this, text);
    }
}
