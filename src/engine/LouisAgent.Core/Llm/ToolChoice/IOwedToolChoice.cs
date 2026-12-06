using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Llm.ToolChoice;

/// <summary>
/// How a model is asked again for the tool its answer owes, such as the choices an identity ends each answer with:
/// some models may be made to call one tool, and others refuse a request that tries.
/// </summary>
/// <remarks>
/// Strategy (Gang of Four), as ADR 0003 names it, beside the stale thinking's and the tool search's: the model decides
/// which way works, so its <c>ILlmProvider</c> picks one, and the turn asks without knowing which model runs. The
/// default, <see cref="ForcedToolChoice"/>, makes the model call the tool.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0003-provider-strategies.md">ADR 0003: provider strategies</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0008-history-is-append-only.md">ADR 0008: history is append-only</seealso>
public interface IOwedToolChoice
{
    /// <summary>The request that asks the model again for the owed tool, from the turn's own options.</summary>
    /// <param name="turn">The options the turn's answer was asked with; left as they are.</param>
    /// <param name="tool">The name of the tool the answer owes.</param>
    ChatOptions Ask(ChatOptions turn, string tool);

    /// <summary>
    /// The client a chat's requests go through on this model, below the replay; the provider's own unless asking
    /// needs something sent on every request.
    /// </summary>
    IChatClient Around(IChatClient inner) => inner;
}
