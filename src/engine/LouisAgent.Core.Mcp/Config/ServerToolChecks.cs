using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Tools;

namespace LouisAgent.Core.Mcp.Config;

/// <summary>
/// Checks the tools one server's settings name: at least one, each named once, none blank, and each making a tool
/// name a model's provider takes, asked of <see cref="ServerToolName"/> that makes it. A server that reads links keeps
/// the name of its reader free, and that name must be one a provider takes too.
/// </summary>
internal static class ServerToolChecks
{
    /// <summary>Every check that fails for this server's tools, each naming its key.</summary>
    public static List<string> FindFailures(string server, McpServerOptions settings)
    {
        var tools = settings.Tools;
        string key = McpServersOptions.KeyOf(server, nameof(McpServerOptions.Tools));
        if (tools.Count == 0)
        {
            var none = new NoToolsNamedHoles(key);
            return [MessageText.Format(McpServersErrorMessage.NoToolsNamed, none)];
        }

        // A server whose own name is refused is told about that alone, since every tool name would repeat it.
        bool isServerNameRight = ServerToolName.IsServerName(server);
        List<string> failures = [];
        HashSet<string> named = [];
        for (int place = 0; place < tools.Count; place++)
        {
            string entryKey = $"{key}:{place}";
            string tool = tools[place];
            if (string.IsNullOrWhiteSpace(tool))
            {
                var blank = new ToolBlankHoles(entryKey);
                failures.Add(MessageText.Format(McpServersErrorMessage.ToolBlank, blank));
                continue;
            }

            if (!named.Add(tool))
            {
                var twice = new ToolNamedTwiceHoles(entryKey, tool);
                failures.Add(MessageText.Format(McpServersErrorMessage.ToolNamedTwice, twice));
                continue;
            }

            if (isServerNameRight && !ServerToolName.IsAccepted(ServerToolName.Of(server, tool)))
            {
                failures.Add(Refused(entryKey, ServerToolName.Of(server, tool)));
                continue;
            }

            if (settings.ReadsLinks && tool == ServerToolName.LinkReaderTool)
                failures.Add(ReaderTaken(entryKey, server, tool));
        }

        if (isServerNameRight && settings.ReadsLinks && !ServerToolName.IsAccepted(ServerToolName.LinkReaderOf(server)))
            failures.Add(Refused(McpServersOptions.KeyOf(server, nameof(McpServerOptions.ReadsLinks)),
                ServerToolName.LinkReaderOf(server)));

        return failures;
    }

    /// <summary>The refusal of a tool that takes the name its server's link reader needs.</summary>
    private static string ReaderTaken(string entryKey, string server, string tool)
    {
        var taken = new ReaderNameTakenHoles(entryKey, tool, ServerToolName.LinkReaderOf(server));
        return MessageText.Format(McpServersErrorMessage.ReaderNameTaken, taken);
    }

    /// <summary>The refusal of a tool whose composed name a provider doesn't take.</summary>
    private static string Refused(string entryKey, string name)
    {
        var refused = new ToolNameRefusedHoles(entryKey, name, ServerToolName.LongestName);
        return MessageText.Format(McpServersErrorMessage.ToolNameRefused, refused);
    }
}
