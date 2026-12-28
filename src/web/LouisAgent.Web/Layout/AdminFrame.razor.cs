using LouisAgent.Web.Access;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Components.Frames;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Layout;

/// <summary>
/// The layout a framework's admin page names, which hands over to the one the site set, for whoever the admin is there
/// for.
/// </summary>
/// <remarks>
/// Bridge (Gang of Four). A page's layout is fixed when it's compiled, and a page in the framework can't name a layout
/// in a site, while a page naming none gets the site's default, which can be its chat's. So the page names this, and
/// which layout it really draws in stays a setting each site can change on its own. Without it every site would repeat
/// that choice in its router, or write a thin page for each of ours. It is also the one place every admin page goes
/// through, so it is a Protection Proxy for them: what stands before the admin is asked here (ADR 0147).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
/// <seealso href="https://refactoring.guru/design-patterns/bridge">Bridge (Refactoring.Guru)</seealso>
/// <seealso href="https://refactoring.guru/design-patterns/proxy">Proxy (Refactoring.Guru)</seealso>
public partial class AdminFrame
{
    private AdminDoor _door = AdminDoor.NotKnown;
    private IAccountAccess _access = NoAccountAccess.Instance;

    /// <summary>The site's layouts, set once by the site.</summary>
    [Inject]
    private SiteFrames Frames { get; set; } = null!;

    [Inject] private IServiceProvider Services { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// <summary>What asks for a second step, where an area named it.</summary>
    private Type? SignIn => Services.GetService<SiteAreas>()?.OperatorSignIn;

    /// <summary>Asks what stands before the admin, and follows it from then on.</summary>
    protected override async Task OnInitializedAsync()
    {
        _access = Services.GetService<IAccountAccess>() ?? NoAccountAccess.Instance;
        _access.AdminDoorChanged += OnDoorChanged;
        await _access.ReadAdminDoorAsync();
        Follow();
    }

    /// <summary>Where the admin isn't there for this person, the site says so as it does of any address.</summary>
    private void Follow()
    {
        if (_access.AdminDoor == _door) return;
        _door = _access.AdminDoor;
        if (_door == AdminDoor.NotThere) Navigation.NotFound();
    }

    private void OnDoorChanged() => _ = InvokeAsync(() =>
    {
        Follow();
        StateHasChanged();
    });

    /// <summary>Stops following, since what accounts say outlives the page.</summary>
    public void Dispose() => _access.AdminDoorChanged -= OnDoorChanged;
}
