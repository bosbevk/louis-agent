namespace LouisAgent.Cli.Lines;

/// <summary>Where the lines of a program go while one chat is open. Any thread may come with one.</summary>
/// <remarks>
/// Strategy: a screen in colour can show a line at once and a plain one has to wait for the chat, and a program needn't
/// know which of the two it has.
/// </remarks>
internal interface ILinePlace
{
    /// <summary>Shows the line now or keeps it until it can. It says no once the chat has closed.</summary>
    bool TryShow(ChatLine line, string text);

    /// <summary>Gives a line that still waits this text. It says no when the line waits no longer.</summary>
    bool TryReplace(ChatLine line, string text);

    /// <summary>
    /// Keeps this text at the bottom, under what stands there. It says no where there is no such place.
    /// </summary>
    bool TrySetBottomLine(string text);
}
