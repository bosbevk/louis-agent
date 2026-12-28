using LouisAgent.Web.Access;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Components.Frames;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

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
    private JsModule? _dialogs;

    /// <summary>The first ask is over, so a door still not known means no answer came.</summary>
    private bool _hasAsked;

    /// <summary>A second step was asked for here, so the page that opens next takes the focus.</summary>
    private bool _isSigningIn, _isFocusDue;

    /// <summary>The site's layouts, set once by the site.</summary>
    [Inject]
    private SiteFrames Frames { get; set; } = null!;

    [Inject] private IServiceProvider Services { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private IJSRuntime Js { get; set; } = null!;

    /// <summary>What asks for a second step, where an area named it.</summary>
    private Type? SignIn => Services.GetService<SiteAreas>()?.OperatorSignIn;

    private ChatText Words => Services.GetService<ChatText>() ?? new ChatText();

    /// <summary>Asks what stands before the admin, and follows it from then on.</summary>
    protected override async Task OnInitializedAsync()
    {
        _access = Services.GetService<IAccountAccess>() ?? NoAccountAccess.Instance;
        _access.AdminDoorChanged += OnDoorChanged;
        await _access.ReadAdminDoorAsync();
        _hasAsked = true;
        Follow();
    }

    /// <summary>Where the admin isn't there for this person, the site says so as it does of any address.</summary>
    private void Follow()
    {
        if (_access.AdminDoor == _door) return;
        _door = _access.AdminDoor;
        if (_door == AdminDoor.NotThere) Navigation.NotFound();
        if (_door == AdminDoor.SecondStep) _isSigningIn = true;
        if (_door != AdminDoor.Open || !_isSigningIn) return;

        _isSigningIn = false;
        _isFocusDue = true;
    }

    /// <summary>
    /// After a sign-in, or a try that got an answer, the focus goes to the heading of the page that took its place.
    /// </summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_isFocusDue) return;

        _isFocusDue = false;
        _dialogs ??= new JsModule(Js, FrameworkScripts.Dialogs);
        await _dialogs.InvokeVoidAsync("focusHeading");
    }

    private async Task TryAgainAsync()
    {
        await _access.ReadAdminDoorAnewAsync();
        Follow();
        // An answer draws a page where the pressed button was.
        _isFocusDue = _door is not (AdminDoor.NotKnown or AdminDoor.NotThere);
    }

    private void OnDoorChanged() => _ = InvokeAsync(() =>
    {
        Follow();
        StateHasChanged();
    });

    /// <summary>Stops following, since what accounts say outlives the page.</summary>
    public ValueTask DisposeAsync()
    {
        _access.AdminDoorChanged -= OnDoorChanged;
        return _dialogs?.DisposeAsync() ?? ValueTask.CompletedTask;
    }
}
