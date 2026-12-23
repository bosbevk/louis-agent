namespace LouisAgent.Cli.Looks;

/// <summary>
/// What your program gives a chat to open with: its name, and a table of what is working. The chat draws them as the
/// terminal allows, and whatever they hold shows as text, never as a colour or a command.
/// </summary>
public sealed record CliLook
{
    /// <summary>Your program's name. When it is blank, the chat opens under its own.</summary>
    public string? Name { get; init; }

    /// <summary>The table's rows, top to bottom. With none there is no table.</summary>
    public IReadOnlyList<CliStatus> Status { get; init; } = [];
}
