using LouisAgent.Web.Access;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Chat.Shell;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace LouisAgent.CodeReview.Pages;

/// <summary>
/// What only this site knows about its chat page: it asks for every toolset, a coding agent needs no place, language or
/// credits, and a prompt from an admin screen waits in the box. The frame is the framework's.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
public partial class ChatPage
{
    /// <summary>What doesn't suit a coding agent, or only says it's coming.</summary>
    private static readonly ChatFeatures Features =
        new(Credits: false, Language: false, Location: false, Projects: false, Unfinished: false);

    private ChatShell _shell = null!;
    private bool _maySeeHost;

    [Inject] private IAccountAccess Access { get; set; } = null!;
    [Inject] private AgentApi Api { get; set; } = null!;
    [Inject] private ChatHandoff Handoff { get; set; } = null!;

    /// <summary>The chat the address names; null for a new one.</summary>
    [Parameter]
    public string? SessionId { get; set; }

    /// <summary>The links to the host's screens, or none at all, so no empty list of links is left.</summary>
    private RenderFragment? HostScreens => _maySeeHost ? DrawHostScreens : null;

    private static void DrawHostScreens(RenderTreeBuilder builder)
    {
        builder.OpenComponent<HostScreenLinks>(0);
        builder.CloseComponent();
    }

    /// <summary>Asks once whether this person may see the host's screens; until then there are no links.</summary>
    protected override async Task OnInitializedAsync() => _maySeeHost = await Access.MaySeeHostAsync();

    /// <summary>A prompt from an admin screen waits in the box, for the person to read and send.</summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender && Handoff.Take() is { } draft)
            await _shell.SetDraftAsync(draft);
    }

    /// <summary>A new chat's session: every toolset the API can load, and the person's time zone.</summary>
    private async Task<string> OpenSessionAsync(ChatOpening opening) =>
        await Api.CreateSessionAsync(await Api.ListAvailableToolsetsAsync(), timeZone: opening.TimeZone);
}
