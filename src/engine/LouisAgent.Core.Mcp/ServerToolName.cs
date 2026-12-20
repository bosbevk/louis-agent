namespace LouisAgent.Core.Mcp;

/// <summary>
/// The one place a server's tool gets its name for the model: the server's name, an underscore, then the tool's own.
/// A server's name holds no underscore, so the first one always ends it.
/// </summary>
/// <remarks>
/// The rule a name is held to is the one every model provider and MCP client takes, the same one a pack's tool names
/// are tested against, so a name made here is accepted wherever a pack's would be.
/// </remarks>
public static class ServerToolName
{
    /// <summary>The most characters a tool's name may have for a model's provider.</summary>
    public const int LongestName = 64;

    /// <summary>The character that ends the server's name and begins the tool's own.</summary>
    private const char Separator = '_';

    /// <summary>The tool's own name that reads a server's links, the one name a server's own tool may not take.</summary>
    public const string LinkReaderTool = "read_link";

    /// <summary>The name the model sees for this server's tool, as <c>gate_look</c>.</summary>
    public static string Of(string server, string tool) => $"{server}{Separator}{tool}";

    /// <summary>The name the model sees for the tool that reads this server's links.</summary>
    public static string LinkReaderOf(string server) => Of(server, LinkReaderTool);

    /// <summary>Whether a model's provider takes this tool name: letters, digits, dashes and underscores, up to 64.</summary>
    public static bool IsAccepted(string name) =>
        name.Length is > 0 and <= LongestName && name.All(IsNameCharacter);

    /// <summary>Whether this is a name a server may have: lowercase letters, digits and dashes, and at least one.</summary>
    public static bool IsServerName(string server) =>
        server.Length > 0 && server.All(character =>
            char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character == '-');

    /// <summary>Whether a character is one a tool's name may hold.</summary>
    private static bool IsNameCharacter(char character) =>
        char.IsAsciiLetterOrDigit(character) || character is Separator or '-';
}
