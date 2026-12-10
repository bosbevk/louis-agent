using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Controls.Bands;
using LouisAgent.Web.Controls.Frames;
using LouisAgent.Web.Controls.Site.Addresses;
using LouisAgent.Web.Controls.Site.Docs;
using LouisAgent.Web.Controls.Site.Slides;
using LouisAgent.Web.Scripts;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Controls.Site;

/// <summary>
/// A site's public frame: a header with the brand, the menu and the actions, the page, a footer, and a corner that
/// floats over every page, with slots for what's a site's own.
/// </summary>
/// <remarks>
/// Template Method, in Razor (Gang of Four), as <see cref="AdminShell"/> is: the frame stays here, and a site's
/// small layout fills in the steps that differ, as ordinary slots the compiler checks. The corner is a slot and not a
/// chat of its own, so the frame knows nothing about what floats there: a site puts its chat widget in, or nothing.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
/// <seealso href="https://refactoring.guru/design-patterns/template-method">Template Method (Refactoring.Guru)</seealso>
public partial class SiteShell
{
    /// <summary>The site's name or logo, at the start of the header.</summary>
    [Parameter]
    public RenderFragment? Brand { get; set; }

    /// <summary>The site's slogan, one short line under the brand (FX79); left empty, the brand stands alone.</summary>
    [Parameter]
    public RenderFragment? Tagline { get; set; }

    /// <summary>
    /// What stage the site is at, such as a <c>StageFlag</c>, beside its name (FX170); empty, nothing stands there.
    /// </summary>
    [Parameter]
    public RenderFragment? Stage { get; set; }

    /// <summary>Where the brand takes you; home unless the site says otherwise.</summary>
    [Parameter]
    public string BrandHref { get; set; } = "/";

    /// <summary>The menu's links.</summary>
    [Parameter]
    public RenderFragment? Links { get; set; }

    /// <summary>What comes after the menu, such as the way into the chat.</summary>
    [Parameter]
    public RenderFragment? Actions { get; set; }

    /// <summary>
    /// A site's settings and lesser links, such as a CV, behind a three-line button at the header's end, in a panel
    /// that stays down the right of the screen; with them go the look switches.
    /// </summary>
    [Parameter]
    public RenderFragment? Settings { get; set; }

    /// <summary>The footer's content.</summary>
    [Parameter]
    public RenderFragment? Footer { get; set; }

    /// <summary>What floats in the lower-right corner of every page, such as the site's chat widget.</summary>
    [Parameter]
    public RenderFragment? Corner { get; set; }

    /// <summary>The page.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The site's menu down the left of a docs page (F164.1), drawn only in the docs layout.</summary>
    [Parameter]
    public RenderFragment? Sidebar { get; set; }

    /// <summary>
    /// What stands beside a docs page in its right column (F164.2), such as the site's chat docked, drawn only in the
    /// docs layout; while it is open, it has the column in place of "On this page".
    /// </summary>
    [Parameter]
    public RenderFragment? Beside { get; set; }

    /// <summary>
    /// What a docs page offers to ask the site's agent about itself (F164.2), drawn at the top of "On this page" so it
    /// hides where that list hides; none, and there is no such button.
    /// </summary>
    [Parameter]
    public PageAsk? AskAboutPage { get; set; }

    /// <summary>
    /// How the site's pages are laid out (F118): flowing, unless the site asks for slides; a page may choose the other
    /// for itself with a <see cref="PageLayoutChoice"/>.
    /// </summary>
    [Parameter]
    public PageLayout Layout { get; set; } = PageLayout.Flow;

    /// <summary>Whether the theme's lines behind the page drift slowly; still by default.</summary>
    [Parameter]
    public bool MovingPage { get; set; }

    /// <summary>
    /// Whether the agent's answer rises from underneath, out of its bar, not beside its place; off by default.
    /// </summary>
    [Parameter]
    public bool AnswerUnder { get; set; }

    /// <summary>
    /// Whether the frame draws the page's section index; on by default. A site may switch it off and keep it for later
    /// (FX175, Louis: "hide this disabled, not use it, not delete it").
    /// </summary>
    [Parameter]
    public bool ShowIndex { get; set; } = true;

    /// <summary>
    /// Whether the frame draws the way back up; on by default. A site may switch it off and keep it for later (FX177).
    /// </summary>
    [Parameter]
    public bool ShowWayUp { get; set; } = true;

    /// <summary>What the page in view asks of the frame: its own layout, when it has one.</summary>
    private readonly PageOptions _options = new();

    /// <summary>The page's choice, else the site's.</summary>
    private PageLayout Laid => _options.Layout ?? Layout;

    /// <summary>Whether the page is drawn in the docs layout's three columns (F164.1).</summary>
    private bool InDocs => Laid == PageLayout.Docs;

    /// <summary>
    /// The frame's root classes: the frame, the layout the page is drawn in, which its styles read, whether the page
    /// behind moves, and whether the agent's answer rises from underneath.
    /// </summary>
    private string SiteClasses => "site " + LayoutClass + (MovingPage ? " page-moves" : "")
                                  + (AnswerUnder ? " answers-under" : "");

    /// <summary>The class the layout's styles read, one for each layout.</summary>
    private string LayoutClass => Laid switch
    {
        PageLayout.Slides => "layout-slides",
        PageLayout.Docs => "layout-docs",
        _ => "layout-flow"
    };

    /// <summary>Redraws when the page makes or takes back its choice, and shuts the menu when a page opens.</summary>
    protected override void OnInitialized()
    {
        _options.Changed += Redraw;
        Nav.LocationChanged += ShutMenu;
    }

    private void Redraw() => InvokeAsync(StateHasChanged);

    [Inject] private IJSRuntime JS { get; set; } = default!;

    [Inject] private NavigationManager Nav { get; set; } = default!;

    [Inject] private IServiceProvider Services { get; set; } = default!;

    /// <summary>The site's addresses (ADR 0107), when the site has them.</summary>
    private SiteAddresses? Addresses => Services.GetService<SiteAddresses>();

    /// <summary>Whether the site offers a theme a visitor can pick (F151.3), for which the switch stands.</summary>
    private bool OffersThemes => SiteAreas.OffersThemes(Services);

    /// <summary>Whether the site has settings, and so the panel behind the three-line button (FX163).</summary>
    private bool HasSettings => Settings is not null;

    /// <summary>The look switches stand in the settings' panel when there is one, else among the actions.</summary>
    private bool LooksInActions => OffersThemes && !HasSettings;

    /// <summary>The header's actions are drawn when the site gives some, or when the switch stands there.</summary>
    private bool HasActions => Actions is not null || LooksInActions;

    /// <summary>Whether the settings' panel is open; it starts shut and stays open as the page scrolls.</summary>
    private bool _settingsOpen;

    /// <summary>The three-line button opens the settings' panel, and shuts it again.</summary>
    private void ToggleSettings() => _settingsOpen = !_settingsOpen;

    /// <summary>
    /// A docs page's own menu goes in the phone's sheet as well as its column (F169.5, Louis's pick "A: the frame
    /// draws it in both places"), so a site hands it over once and a phone keeps one menu button.
    /// </summary>
    private bool PagesInSheet => InDocs && Sidebar is not null;

    /// <summary>
    /// The menu holds the links, the actions, a docs page's menu and, for a phone, the settings (FX208), so it stands
    /// when the site has any of them.
    /// </summary>
    private bool HasMenu => Links is not null || HasActions || HasSettings || PagesInSheet;

    /// <summary>Whether the sheet a phone opens from the menu button is open (F151.6); it starts shut.</summary>
    private bool _menuOpen;

    /// <summary>The menu button opens the sheet, and shuts it again.</summary>
    private void ToggleMenu() => _menuOpen = !_menuOpen;

    /// <summary>
    /// A link taken from the sheet opens its page with the sheet shut. A press in the sheet that goes nowhere, such as
    /// opening the demos' list, keeps it open.
    /// </summary>
    private void ShutMenu(object? sender, LocationChangedEventArgs e)
    {
        if (!_menuOpen) return;
        _menuOpen = false;
        Redraw();
    }

    /// <summary>Where the address points: the page, and the place on it when it names one (F118, ADR 0107).</summary>
    private SiteAddress Here =>
        Addresses?.Read(Nav.Uri) ?? new SiteAddress(Nav.ToAbsoluteUri(Nav.Uri).AbsolutePath);

    /// <summary>
    /// The page's own address, without the place on it (F118): the main column is keyed by it, so a new page draws a
    /// new column and its entrance plays, while a move within the page keeps the one there.
    /// </summary>
    private string PagePath => Here.Page;

    /// <summary>The page's areas (F118): the bands fill it as they draw, and the index on the left reads it.</summary>
    private readonly PageAreas _areas = new();

    private JsModule? _motion;

    /// <summary>The frame's own module (F110): the progress line, the compact header, the index, the reveals.</summary>
    private JsModule Motion => _motion ??= new JsModule(JS, FrameworkScripts.SiteShell);

    /// <summary>
    /// Attaches the motion after every render, not only the first: a page that just drew has reveals to observe, and
    /// the module hangs its listeners once. It is told what a place's address on this page starts with, so the
    /// address bar can follow the visitor, and the place the address names, so a page opened on one goes there.
    /// </summary>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var here = Here;
        string? arrive = here.Section is null ? null : here.Turn is { } turn ? $"{here.Section}/{turn}" : here.Section;
        await Motion.InvokeVoidAsync("attach", PlaceBase, arrive);
    }

    /// <summary>
    /// What a place's address on this page starts with; none on a site without addresses, or on a page they can't
    /// read, such as one whose route takes a parameter, where the address bar stays on the page's own address.
    /// </summary>
    private string? PlaceBase
    {
        get
        {
            var addresses = Addresses;
            if (addresses?.Read(Nav.Uri) is not { } read) return null;
            return addresses.Base(read.Page);
        }
    }

    /// <summary>
    /// Takes the listeners down and lets the module go; a closed browser tab has no JS runtime to tell.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        _options.Changed -= Redraw;
        Nav.LocationChanged -= ShutMenu;
        if (_motion is null) return;
        try
        {
            await _motion.InvokeVoidAsync("detach");
        }
        catch (JSDisconnectedException)
        {
        }

        await _motion.DisposeAsync();
    }
}
