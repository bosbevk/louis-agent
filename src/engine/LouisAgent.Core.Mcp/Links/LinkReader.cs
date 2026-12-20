using System.Globalization;
using System.Text.Json;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Connecting.Acceptance;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Failures;
using LouisAgent.Core.Mcp.Messages.Holes.Links.Reader;
using LouisAgent.Core.Mcp.Tools;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Links;

/// <summary>
/// A server's read tool: it reads what a link from one of the server's tools points to, by the handle the model was
/// given, only in the chat the link was given in, and once, from that server alone. What comes back reaches the model
/// framed, a picture or a PDF as the name of the chat's file that keeps it.
/// </summary>
/// <remarks>
/// Adapter (Gang of Four), as <see cref="ServerTool" /> is: the engine calls an <see cref="AIFunction" />, and this
/// turns that into a <c>resources/read</c> of the address the handle stands for. The model holds only the handle, so it
/// can't have anything read that the server didn't point to in this chat.
/// </remarks>
/// <param name="server">The server's name in the settings.</param>
/// <param name="links">Where each chat's links of the server are kept.</param>
/// <param name="connection">The way to the server.</param>
/// <param name="acceptance">Whether the server's tools are still the accepted ones, asked before each read.</param>
/// <param name="limits">The host's limits on servers, of which how many links a chat keeps and for how long.</param>
/// <param name="trusted">Whether the settings trust the server, so a read from it needs nobody's yes.</param>
/// <param name="files">The files of the chat whose turn runs, where a picture or a PDF is kept.</param>
/// <param name="log">Where a developer reads why a read failed.</param>
/// <seealso href="https://refactoring.guru/design-patterns/adapter">Refactoring.Guru: Adapter</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
internal sealed class LinkReader(
    string server,
    ServerLinkBook links,
    ServerConnection connection,
    IToolsAcceptance acceptance,
    McpServerLimits limits,
    bool trusted,
    ISessionFiles files,
    ILogger log) : AIFunction
{
    /// <summary>The one parameter's name, which the model writes the handle under.</summary>
    private const string HandleParameter = "handle";

    /// <summary>How the schema is written, as JSON Schema names its keys.</summary>
    private static readonly JsonSerializerOptions SchemaJson = new(JsonSerializerDefaults.Web);

    /// <summary>The name the model calls it by: <c>gate_read_link</c>.</summary>
    public override string Name { get; } = ServerToolName.LinkReaderOf(server);

    /// <summary>What it reads, from which server, for how long, and which kinds.</summary>
    public override string Description { get; } = DescriptionFor(server, limits);

    /// <summary>Its one parameter, the handle, and nothing else.</summary>
    public override JsonElement JsonSchema { get; } = SchemaFor(server);

    /// <summary>Where it came from, and a read's effect when its server is trusted.</summary>
    public override IReadOnlyDictionary<string, object?> AdditionalProperties { get; } =
        ServerToolEffect.PropertiesOf(server, ServerToolEffect.OfReader(trusted));

    /// <summary>
    /// Reads the link the handle stands for in this chat, and gives what came back as the model reads it.
    /// </summary>
    /// <exception cref="EffectNotAppliedException">
    /// The chat has no link under that handle, the server was never reached, its tools are no longer the accepted ones,
    /// or it no longer has what the link pointed to, so nothing was read.
    /// </exception>
    /// <exception cref="ServerToolException">The read gave no result.</exception>
    /// <exception cref="OperationCanceledException">The caller stopped it, and only then.</exception>
    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        // Only a link this chat was given, by the handle the model wrote; anything else is never sent.
        if (ChatKey.Current is not { } chat) throw NotInThisChat();
        ServerLink link = FindLink(chat, arguments) ?? throw NotInThisChat();

        ReadResourceResult answer;
        try
        {
            answer = await connection.ReadAsync(link.Uri, acceptance, cancellationToken);
        }
        catch (Exception failure)
        {
            // The caller's own stop comes first: a failure in the same moment is nobody's news any more.
            cancellationToken.ThrowIfCancellationRequested();

            var why = new CallFailedWhyHoles(Name, ServerWords.ForLog(ServerToolFailure.OfReadForLog(failure)));
            log.Log(LogLevel.Debug, McpServersLogMessage.CallFailedWhy, why);
            throw ServerToolFailure.OfRead(failure, Name, server);
        }

        // A JSON text, as .NET's own functions hand theirs back, so a recorded answer is played back to the same bytes.
        string words = new LinkContents(link, links.LinksOf(chat), files).WordsOf(answer);
        string read = ServerToolAnswer.Framed(words, Name).Text;
        return JsonSerializer.SerializeToElement(read, AIJsonUtilities.DefaultOptions);
    }

    /// <summary>The link this chat was given under the handle the model wrote, if it is still kept.</summary>
    private ServerLink? FindLink(ChatKey chat, AIFunctionArguments arguments) =>
        arguments.TryGetValue(HandleParameter, out object? written) && TextOf(written) is { } handle
            ? links.Find(chat, handle)
            : null;

    /// <summary>The model's argument as text, whether it came as a string or as JSON's.</summary>
    private static string? TextOf(object? written) => written switch
    {
        string text => text,
        JsonElement { ValueKind: JsonValueKind.String } json => json.GetString(),
        _ => null,
    };

    /// <summary>Nothing was asked of the server, in the same words whatever the handle was.</summary>
    private EffectNotAppliedException NotInThisChat()
    {
        var notHere = new LinkNotInThisChatHoles(Name, server, LastForOf(limits), KeptOf(limits));
        return new EffectNotAppliedException(MessageText.Format(McpServersToolMessage.LinkNotInThisChat, notHere));
    }

    /// <summary>What it reads, from which server, for how long, and which kinds, in the model's words.</summary>
    private static string DescriptionFor(string server, McpServerLimits limits)
    {
        var described = new LinkReaderDescriptionHoles(server, ServerLink.HandleOf(server, 1), LastForOf(limits),
            KeptOf(limits), ServerFile.KindsRead);
        return MessageText.Format(McpServersToolMessage.LinkReaderDescription, described);
    }

    /// <summary>The schema of its one parameter, the handle, with a server's first handle as the example.</summary>
    private static JsonElement SchemaFor(string server)
    {
        var example = new LinkHandleDescriptionHoles(ServerLink.HandleOf(server, 1));
        var handle = new HandleSchema("string",
            MessageText.Format(McpServersToolMessage.LinkHandleDescription, example));
        var properties = new HandleProperties(handle);
        var schema = new ParametersSchema("object", properties, [HandleParameter], AdditionalProperties: false);
        return JsonSerializer.SerializeToElement(schema, SchemaJson);
    }

    /// <summary>How long a link reads, as the model reads it.</summary>
    private static string LastForOf(McpServerLimits limits) => new Duration(limits.LinksLastFor).Text;

    /// <summary>How many links a chat keeps, as the model reads it.</summary>
    private static string KeptOf(McpServerLimits limits) =>
        limits.LinksKept.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>The schema of the tool's parameters: one object holding the handle, which it needs.</summary>
    private sealed record ParametersSchema(
        string Type,
        HandleProperties Properties,
        IReadOnlyList<string> Required,
        bool AdditionalProperties);

    /// <summary>The one property the parameters hold.</summary>
    private sealed record HandleProperties(HandleSchema Handle);

    /// <summary>The handle's schema: a text, and what it is.</summary>
    private sealed record HandleSchema(string Type, string Description);
}
