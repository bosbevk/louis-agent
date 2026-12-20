using LouisAgent.Core.Mcp.Tests.Servers;
using LouisAgent.Core.Mcp.Tests.Servers.Resources;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Tests.Hosting.Pictures;

/// <summary>
/// What a host's chat needs of a made-up camera: a server whose one tool captures and answers with links, the settings
/// that trust it and let the agent read its links, and the words a made-up model says in turn.
/// </summary>
internal static class GateCamera
{
    /// <summary>
    /// Makes the server's one tool, <c>look</c>, a read that answers with a link to a picture at its made-up address,
    /// and reads with a picture, and gives the settings that trust it, read its links and accept the list it gives now.
    /// </summary>
    public static McpServerOptions Fit(MadeUpServer gate, params string[] addresses)
    {
        gate.Lists = _ => new ListToolsResult
        {
            Tools =
            [
                new Tool
                {
                    Name = "look",
                    Annotations = new ToolAnnotations { ReadOnlyHint = true }
                }
            ]
        };
        string[] links = addresses.Length == 0 ? [MadeUpResources.Address] : addresses;
        gate.Answers = (_, _) => Task.FromResult(Linking(links));
        gate.Reads = (read, _) => Task.FromResult(MadeUpResources.Jpeg(read.Uri));
        McpServerOptions settings = gate.Accept();
        settings.Trusted = true;
        settings.ReadsLinks = true;
        return settings;
    }

    /// <summary>A capture's answer: a link to a picture, named <c>gate.jpg</c>, at each of these addresses.</summary>
    public static CallToolResult Linking(params string[] addresses) => new()
    {
        Content =
        [
            .. addresses.Select(address => new ResourceLinkBlock
            {
                Name = "gate.jpg",
                MimeType = address.EndsWith(".txt", StringComparison.Ordinal) ? "text/plain" : "image/jpeg",
                Uri = address,
            })
        ]
    };

    /// <summary>The model's next reply: a call of this tool, with these arguments.</summary>
    public static Func<IList<ChatMessage>, ChatResponse> Calls(string id, string tool,
        params (string Name, string Value)[] arguments) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant,
        [
            new FunctionCallContent(id, tool,
                arguments.ToDictionary(argument => argument.Name, argument => (object?)argument.Value))
        ]));

    /// <summary>The model's next reply: these words.</summary>
    public static Func<IList<ChatMessage>, ChatResponse> Says(string words) => _ =>
        new ChatResponse(new ChatMessage(ChatRole.Assistant, words));

    /// <summary>The pack's model's next reply: what it saw in the picture, as the record it was asked for.</summary>
    public static Func<IList<ChatMessage>, ChatResponse> Sees(string seen) =>
        Says($$"""{"seen":"{{seen}}"}""");
}
