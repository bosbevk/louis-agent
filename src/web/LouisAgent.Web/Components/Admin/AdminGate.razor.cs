using LouisAgent.Web.Access;
using LouisAgent.Web.Storage;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Components.Admin;

/// <summary>
/// Says what went wrong. When an API without accounts wants the portal's key, it asks for it and keeps it in this
/// browser, then tells the page to read again.
/// </summary>
public partial class AdminGate
{
    private string? _keyDraft;

    [Inject] private ChatStore Store { get; set; } = null!;
    [Inject] private IServiceProvider Services { get; set; } = null!;

    /// <summary>With accounts who is signed in opens the admin, so only a host without them asks for a key.</summary>
    private bool AsksForKey => NeedsKey &&
                               (Services.GetService<IAccountAccess>() ?? NoAccountAccess.Instance).AdminDoor ==
                               AdminDoor.Key;

    private static string KeyHelp => AdminGateWords.Words[AdminGatePart.KeyHelp];
    private static string KeyLabel => AdminGateWords.Words[AdminGatePart.KeyLabel];
    private static string SaveText => AdminGateWords.Words[AdminGatePart.Save];

    /// <summary>What went wrong.</summary>
    [Parameter, EditorRequired]
    public string Error { get; set; } = "";

    /// <summary>The API refused the key, so the box to enter one is shown.</summary>
    [Parameter]
    public bool NeedsKey { get; set; }

    /// <summary>A key was saved; the page reads again with it.</summary>
    [Parameter]
    public EventCallback OnSaved { get; set; }

    /// <summary>Keeps the key typed in this browser, empties the box, and lets the page read again.</summary>
    private async Task SaveKeyAsync()
    {
        await Store.SaveAdminKeyAsync(_keyDraft ?? "");
        _keyDraft = null;
        await OnSaved.InvokeAsync();
    }
}
