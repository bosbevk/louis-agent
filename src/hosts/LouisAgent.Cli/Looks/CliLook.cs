namespace LouisAgent.Cli.Looks;

/// <summary>
/// What your program gives a chat to open with: a card that says who it is, and a table of what is working. The chat
/// draws them as the terminal allows, and whatever they hold shows as text, never as a colour, a link or a command.
/// </summary>
public sealed record CliLook
{
    /// <summary>
    /// Your program's name. When it is blank, the chat opens as louis-agent, the framework it is built on.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>Your program's own version, such as <c>0.1.0</c>. It shows after the name, and only with one.</summary>
    public string? Version { get; init; }

    /// <summary>What your program is for, in one short line. It stands under the name.</summary>
    public string? Purpose { get; init; }

    /// <summary>
    /// Where your program lives on the web, as a person would type it. In a window too narrow for it beside the name,
    /// it is left out.
    /// </summary>
    public string? Address { get; init; }

    /// <summary>The table's rows, top to bottom. With none there is no table.</summary>
    public IReadOnlyList<CliStatus> Status { get; init; } = [];
}
