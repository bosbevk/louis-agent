using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Turns;

/// <summary>
/// Says a chat has had its messages, under the message it no longer took, with the button that leaves it for a new
/// one. A chat that wires no button, such as a recording, still shows the words.
/// </summary>
public partial class FullChatNotice
{
    /// <summary>What the API said, with how many messages a chat takes.</summary>
    [Parameter, EditorRequired]
    public string Words { get; set; } = "";

    /// <summary>What a tap on the button does: the chat's owner leaves this one, and sends nothing.</summary>
    [Parameter]
    public EventCallback OnStartNew { get; set; }
}
