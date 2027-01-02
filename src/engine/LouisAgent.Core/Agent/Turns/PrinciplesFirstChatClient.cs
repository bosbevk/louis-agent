using System.Runtime.CompilerServices;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Turns;

/// <summary>
/// Puts the principles first on every request a model core hands out is sent, before any system message of the
/// request's own, so the summary model and every model a pack is given read them as the agent does.
/// </summary>
/// <remarks>
/// Decorator, as Microsoft.Extensions.AI's own middleware is: one layer over the client, through both of its doors,
/// so a pack can't step around it by streaming, and a pack still takes a plain <see cref="IChatClient"/>.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0020-principles-for-every-agent.md">ADR 0020: principles for every agent</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0028-packs-stay-convertible-to-mcp.md">ADR 0028: packs stay convertible to MCP</seealso>
internal sealed class PrinciplesFirstChatClient(IChatClient inner) : DelegatingChatClient(inner)
{
    /// <summary>The principles, as every prompt opens with them, in the same bytes on every machine.</summary>
    private static readonly Lazy<string> Principles =
        new(() => AgentEngine.Normalise(PromptCatalog.Get(SkillFiles.Principles)!.Body));

    /// <summary>Asks for the whole answer, the principles first.</summary>
    public override Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        base.GetResponseAsync(First(messages), options, cancellationToken);

    /// <summary>Streams the answer, the principles first.</summary>
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var update in base.GetStreamingResponseAsync(First(messages), options, cancellationToken))
            yield return update;
    }

    /// <summary>The request's messages with the principles before them.</summary>
    private static List<ChatMessage> First(IEnumerable<ChatMessage> messages) =>
        [new ChatMessage(ChatRole.System, Principles.Value), .. messages];
}
