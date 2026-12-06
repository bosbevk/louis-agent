using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Llm.ToolChoice;

/// <summary>
/// For a model that refuses to be made to call a tool: it is asked again with the turn's own tools and thinking, and
/// left to choose, while the engine runs only the owed tool and checks the call came.
/// </summary>
/// <remarks>
/// The tools stay the ones every request of the chat sent, since the model checks its thinking against them, and a
/// changed list or a changed choice of tool would fail that check or lose the cached prompt.
/// </remarks>
public sealed class AutoToolChoice : IOwedToolChoice
{
    /// <summary>The one there is; it holds nothing.</summary>
    public static readonly AutoToolChoice Instance = new();

    /// <summary>The turn's options, left to the model's choice.</summary>
    public ChatOptions Ask(ChatOptions turn, string tool)
    {
        var asked = turn.Clone();
        asked.ToolMode = ChatToolMode.Auto;
        return asked;
    }
}
