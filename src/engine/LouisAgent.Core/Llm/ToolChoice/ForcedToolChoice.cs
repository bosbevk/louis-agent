using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Llm.ToolChoice;

/// <summary>
/// The default: the model is made to call the owed tool, with no thinking asked for, since a model on a thinking
/// budget refuses a request that forces a tool, and one that thinks on its own skips its thinking for it.
/// </summary>
public sealed class ForcedToolChoice : IOwedToolChoice
{
    /// <summary>The one there is; it holds nothing.</summary>
    public static readonly ForcedToolChoice Instance = new();

    /// <summary>The turn's options with the tool required and no thinking asked for.</summary>
    public ChatOptions Ask(ChatOptions turn, string tool)
    {
        var required = turn.Clone();
        required.ToolMode = ChatToolMode.RequireSpecific(tool);
        required.Reasoning = null;
        return required;
    }
}
