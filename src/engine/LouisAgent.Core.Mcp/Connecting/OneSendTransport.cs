using System.Text.Json.Nodes;
using System.Threading.Channels;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Connecting;

/// <summary>
/// The SDK's way to a server, with one thing refused: a tool call or a read that is sent a second time. A tool may have
/// acted on the first, so a call or a read leaves this process once, whatever the server answers.
/// </summary>
/// <remarks>
/// Decorator (Gang of Four): the SDK sends a call or a read again by itself, deep in its own client, when a server asks
/// for another round before it finishes. Every message passes here as it leaves, so this is where that can be stopped.
/// </remarks>
/// <param name="server">The server's name, for the message of a refusal.</param>
/// <param name="inner">The SDK's own transport.</param>
/// <seealso href="https://refactoring.guru/design-patterns/decorator">Refactoring.Guru: Decorator</seealso>
internal sealed class OneSendTransport(string server, IClientTransport inner) : IClientTransport
{
    /// <summary>The name the SDK calls the server by.</summary>
    public string Name => inner.Name;

    /// <summary>Opens the SDK's session with the server, and watches what leaves on it.</summary>
    public async Task<ITransport> ConnectAsync(CancellationToken cancellationToken = default) =>
        new Session(server, await inner.ConnectAsync(cancellationToken));

    /// <summary>One session with the server: the SDK's own, but for the second send of a call or a read.</summary>
    private sealed class Session(string server, ITransport inner) : ITransport
    {
        /// <summary>The session's id, which a stop is told by; none when the server keeps no sessions.</summary>
        public string? SessionId => inner.SessionId;

        /// <summary>What the server sends.</summary>
        public ChannelReader<JsonRpcMessage> MessageReader => inner.MessageReader;

        /// <summary>Sends a message, unless it is a call or a read that was sent before.</summary>
        /// <exception cref="NotSupportedException">The server asked for another round of a call or a read.</exception>
        public async Task SendMessageAsync(JsonRpcMessage message, CancellationToken cancellationToken = default)
        {
            if (IsSecondSend(message))
            {
                var anotherRound = new AskedForAnotherRoundHoles(server);
                throw new NotSupportedException(MessageText.Format(McpServersErrorMessage.AskedForAnotherRound,
                    anotherRound));
            }

            await inner.SendMessageAsync(message, cancellationToken);
        }

        /// <summary>Ends the session, and tells a server that keeps it.</summary>
        public ValueTask DisposeAsync() => inner.DisposeAsync();

        /// <summary>
        /// Whether this is a tool call or a read that answers a server's wish for another round: only such a one
        /// carries the server's state or the answers to its questions beside what it first asked.
        /// </summary>
        private static bool IsSecondSend(JsonRpcMessage message) =>
            message is JsonRpcRequest
            {
                Method: RequestMethods.ToolsCall or RequestMethods.ResourcesRead,
                Params: JsonObject sent,
            } &&
            (sent.ContainsKey("requestState") || sent.ContainsKey("inputResponses"));
    }
}
