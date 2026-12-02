using LouisAgent.Abstractions.Sites;
using LouisAgent.Web.Api;
using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Site.Addresses;
using LouisAgent.Web.Controls.Site.Slides;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Controls.Widget.Door.Answering;
using LouisAgent.Web.Controls.Widget.Layouts;
using LouisAgent.Web.Controls.Widget.Pieces;
using LouisAgent.Web.Scripts;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace LouisAgent.Web.Controls.Widget;

/// <summary>
/// A chat any page or layout drops in with one tag (F109.3): a button folded in a corner, a panel with the chat's
/// own list and composer, opened as the identity the page names, on a runner and a store of its own.
/// </summary>
/// <remarks>
/// Facade, in Razor (Gang of Four): the chat frame's parts (the list, the composer, the notice) and the runner that
/// gives a turn its life are the same ones <c>ChatShell</c> is built from, behind one small tag with the identity as
/// its one setting; nothing of the chat is written twice. Its store keeps its chats under a key of its own, so a
/// site's chat page never lists the widget's conversations.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
/// <seealso href="https://refactoring.guru/design-patterns/facade">Facade (Refactoring.Guru)</seealso>
public partial class ChatWidget : IAsyncDisposable
{
    /// <summary>Where the widget's own chats are kept, apart from the chat page's.</summary>
    private const string ChatsKey = "louis-agent.widget-chats";

    private JsModule? _module;

    /// <summary>
    /// What the guide is doing: the site's for this identity when it keeps one (FX135), so a widget in the next
    /// layout carries the talk on; else this widget's own.
    /// </summary>
    private KeptGuide _kept = new();

    /// <summary>Whether the panel is open, kept with the guide.</summary>
    private bool Open { get => _kept.Open; set => _kept.Open = value; }

    /// <summary>
    /// Whether the panel is drawn: when it is open, and always in place (F185.2), which leaves the kept guide's open
    /// state to the site's other widget.
    /// </summary>
    private bool Shown => Open || WidgetLook.IsAlwaysOpen(Standing);

    /// <summary>
    /// Whether the widget folds to a button at all: in place it never does, so it has neither the round button nor
    /// the tour's.
    /// </summary>
    private bool Folds => !WidgetLook.IsAlwaysOpen(Standing);

    /// <summary>How big the panel is, kept with the guide.</summary>
    private ChatWindowSize Size { get => _kept.Size; set => _kept.Size = value; }

    [Inject] private AgentApi Api { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private ChatSettings Settings { get; set; } = default!;
    [Inject] private CurrencyState Currency { get; set; } = default!;
    [Inject] private ChatText Text { get; set; } = default!;
    [Inject] private NavigationManager Nav { get; set; } = default!;
    [Inject] private IServiceProvider Services { get; set; } = default!;

    /// <summary>
    /// Who answers: the identity a session opens as, by the name the host's catalogue knows. None (or blank) opens it
    /// with no identity, so the host's default agent answers, as on a site with no identity of its own.
    /// </summary>
    /// <remarks>
    /// Louis's pick "The widget may name none", chosen over "A blank name" and "Give the site an identity" (F185.2):
    /// a null name is the one wire's value for no identity, never an empty name the API would have to forgive.
    /// </remarks>
    [Parameter] public string? Identity { get; set; }

    /// <summary>
    /// The toolsets the session asks for; none by default, since the identity's own packs come with it.
    /// </summary>
    [Parameter]
    public IEnumerable<string> Toolsets { get; set; } = [];

    /// <summary>The panel's title.</summary>
    [Parameter]
    public string Title { get; set; } = "Ask";

    /// <summary>The mark on the panel head's orb: the title's first letter, as the agent's bar wears it.</summary>
    private string? Initial => Orb.Orb.InitialOf(Title);

    /// <summary>What the panel says before the first question.</summary>
    [Parameter]
    public string Greeting { get; set; } = "Ask me anything.";

    /// <summary>The composer's placeholder.</summary>
    [Parameter]
    public string Placeholder { get; set; } = "Ask a question…";

    /// <summary>What the folded button says.</summary>
    [Parameter]
    public string ButtonText { get; set; } = "?";

    /// <summary>The button's label while the panel is folded.</summary>
    [Parameter]
    public string OpenLabel { get; set; } = "Open the chat";

    /// <summary>The button's label while the panel is open.</summary>
    [Parameter]
    public string CloseLabel { get; set; } = "Close the chat";

    /// <summary>
    /// The words on the page's tour button, alone in the folded corner since FX114 (F118); none, and there is no tour.
    /// </summary>
    [Parameter]
    public string? TourLabel { get; set; }

    /// <summary>What the tour asks the guide.</summary>
    [Parameter]
    public string TourQuestion { get; set; } = "Walk me through this page from its top, one section at a time.";

    /// <summary>
    /// The words on the tour's button once a conversation has started (FX117), which picks it up again; none, and the
    /// tour always starts afresh.
    /// </summary>
    [Parameter]
    public string? ResumeLabel { get; set; }

    /// <summary>
    /// What resuming tells the guide; the page the visitor is on now goes with it, as with every message.
    /// </summary>
    [Parameter]
    public string ResumeQuestion { get; set; } = "Let's carry on with the tour.";

    /// <summary>
    /// Whether the chat shows the agent's work, what it thought and the tools it called (F128.1). A site's visitor
    /// may want the answer alone: off, they see its words and a thinking label.
    /// </summary>
    [Parameter]
    public bool ShowWork { get; set; } = true;

    /// <summary>
    /// How the widget stands: a corner, as every site has had, a bar at the page's foot (F134.3), or docked beside the
    /// page (F164.2), or in place, always open in a box the page draws (F185.2).
    /// </summary>
    [Parameter]
    public WidgetLayout Layout { get; set; } = WidgetLayout.Corner;

    /// <summary>The layout the page in view is drawn in, which a site's frame tells its corner.</summary>
    [CascadingParameter] public PageLayout Page { get; set; } = PageLayout.Flow;

    /// <summary>
    /// How the widget stands on the page in view: on a page of slides the bar is the corner (FX247), and so is every
    /// way to stand while the guide in place has folded the guide (F185.2).
    /// </summary>
    private WidgetLayout Standing => WidgetLook.On(Layout, Page, _kept.Folded);

    /// <summary>What the widget adds to its own class for its layout.</summary>
    private string WidgetState => WidgetLook.StateOf(Standing, Open);

    /// <summary>A conversation has started and the site offers to pick it up again.</summary>
    private bool CanResume => ResumeLabel is not null && Runner.Chat is { Turns.Count: > 0 };

    private ChatRunner Runner { get; set; } = default!;

    /// <summary>The module beside this component that reads the page (F115), imported on first use.</summary>
    private JsModule Module => _module ??= new JsModule(JS, FrameworkScripts.Widget);

    /// <summary>
    /// The runner over the site's API, on a store of its own, opening every session as the identity; the kept one when
    /// the site keeps its guide, with its panel as it was. It then joins the guide's widgets, and hears the door and
    /// the guide's page moves through its place in line, only while it answers (F185.2).
    /// </summary>
    protected override void OnInitialized()
    {
        if (Services.GetService<GuideKeeper>() is { } keeper) _kept = keeper.For(Identity);
        Windows = Services.GetService<AgentWindows>();
        Runner = _kept.Runner ??= new ChatRunner(Api, new ChatStore(JS, Settings, ChatsKey), Text, OpenSessionAsync);
        Runner.Changed += OnRunnerChanged;
        Currency.Changed += Redraw;
        _answerer = _kept.Join(Door, OnAsked, OnToolCalled, Redraw);
        _place = new PlaceWatch(_answerer, Module);
    }

    /// <summary>This widget's place among the guide's widgets, which says whether it answers now.</summary>
    private Answerer _answerer = default!;

    /// <summary>The watch on the box a page gave it, which hands it the answering while the box is in view.</summary>
    private PlaceWatch _place = default!;

    /// <summary>Drawn, a widget in place starts watching its box, once (F185.2).</summary>
    protected override Task OnAfterRenderAsync(bool firstRender) => _place.WatchAsync(Standing);

    /// <summary>The way in from a button anywhere on the site (F118), when the site has one.</summary>
    private GuideDoor? Door => Services.GetService<GuideDoor>();

    /// <summary>A button asked the guide a question, or only opened it (F164.2).</summary>
    private void OnAsked(string? question) => InvokeAsync(() => AskAsync(question));

    /// <summary>
    /// The panel opens and the question goes as if the visitor had typed it; with none, the panel only opens. A
    /// minimised panel comes back, so the answer is never hidden (F127.2). In place it is open already, and leaves the
    /// shared panel shut, so the site's folded widget stays a button (F185.2).
    /// </summary>
    private async Task AskAsync(string? question)
    {
        if (Folds) _kept.Unfold();
        StateHasChanged();
        if (question is null) return;

        Runner.Draft = question;
        await SendAsync();
    }

    /// <summary>
    /// A card the guide offered was clicked (F127.4.1): its label goes as if the visitor had typed it.
    /// </summary>
    private Task ChooseAsync(string label)
    {
        if (Runner.Streaming) return Task.CompletedTask;
        Runner.Draft = label;
        return SendAsync();
    }

    /// <summary>
    /// The guide takes the visitor to a place (F117, ADR 0107): on a ShowPage call the address is read into the page
    /// and the place on it; the browser goes to the page only when it is another one, and the module scrolls to the
    /// place, opens a card or turns a paged section, and lights it once the page has it. Any other tool is the chat's.
    /// It comes only to the widget that answers, so the move is made once (F185.2).
    /// </summary>
    private void OnToolCalled(Block block)
    {
        // An ask to a business whose window is on the page is that window's to show (F127.4.2).
        if (Windows?.Take(block) == true)
        {
            _ = InvokeAsync(FoldForTheWindowAsync);
            return;
        }

        if (ShowPageCall.PathOf(block) is not { } path || Addresses is not { } addresses) return;
        if (GuidePlaces.Target(path, addresses) is not { } target) return;

        // A place on the visitor's page goes to its windows with its turn (F160): a recorded talk that is that place
        // plays it. A place on another page is gone to first.
        if (target.Page != PageAddress) Nav.NavigateTo(addresses.Address(target.Page, null));
        else if (GuidePlaces.TurnOf(path, addresses) is { } turn) Windows?.Turn(turn.Place, turn.Turn);
        _ = InvokeAsync(() => ShowPlaceAsync(target.Page, target.Place, addresses));
    }

    /// <summary>
    /// Shows the place the guide named (FX146): a piece selected before is let go first, unless it is the one shown,
    /// so a stale chip never goes with the next message; a piece shown is selected again by the page's own event.
    /// </summary>
    private async Task ShowPlaceAsync(string page, string? place, SiteAddresses addresses)
    {
        if (Piece is not null && Piece.Id != place)
        {
            await ClearPieceAsync();
            StateHasChanged();
        }

        // The bar shows the place's address as the rule writes it, so /parts/1 shows as /parts.
        if (place is not null)
            await Module.InvokeVoidAsync("showArea", place, addresses.Address(page, null),
                GuidePlaces.AddressOf(place, addresses, page));
    }

    /// <summary>
    /// The page's windows, which show a business's talk when the guide asks it (F127.4.2), if the site has them. Taken
    /// once, when the widget starts (FX150): the stream's redraws arrive on a timer, which may fire after the page's
    /// services are gone.
    /// </summary>
    private AgentWindows? Windows { get; set; }

    /// <summary>
    /// On a narrow screen the guide's panel covers the page, so the module brings the business's window into view and
    /// the guide folds to its head (F127.4.2's 390 px check); on a wide one it stays open beside the stage.
    /// </summary>
    /// <remarks>
    /// Of three: always folding hides the guide's own line on a wide screen, where the stage is in view anyway; only
    /// saying so leaves a phone's visitor to find the window behind the panel.
    /// </remarks>
    private async Task FoldForTheWindowAsync()
    {
        if (!await Module.InvokeAsync<bool>("showWindow", ".live-chat")) return;
        Size = ChatWindowSize.Minimised;
        StateHasChanged();
    }

    /// <summary>
    /// The guide's stream moved on: the chat draws again, and a window showing an ask's talk does too.
    /// </summary>
    private void OnRunnerChanged()
    {
        Windows?.Move();
        Redraw();
    }

    /// <summary>The site's addresses (ADR 0107), when the site has them.</summary>
    private SiteAddresses? Addresses => Services.GetService<SiteAddresses>();

    /// <summary>The watch for a piece the visitor selects (F127.7).</summary>
    private PieceWatch? _watch;

    /// <summary>
    /// The piece the visitor selected, which every message carries until the chip is closed. It is kept with the
    /// guide, so every widget of the guide draws its chip and sends it.
    /// </summary>
    private PageArea? Piece { get => _kept.Piece; set => _kept.Piece = value; }

    /// <summary>The chip's words: what the guide is being asked about.</summary>
    private string PieceLabel => string.Format(Text.AboutPiece, Piece?.Heading);

    /// <summary>
    /// A piece picked on the page: the guide is asked about it at once, as the door asks. The page has one click
    /// watch however many widgets the guide has, so the question goes to the widget that answers now, which opens.
    /// </summary>
    private void PickPiece(PageArea piece)
    {
        Piece = piece;
        if (Runner.Streaming) return;
        _answerer.Ask(string.Format(Text.ExplainPiece, piece.Heading));
    }

    /// <summary>
    /// Where the visitor is looking: a piece the guide showed, or a card the visitor opened, is selected with
    /// nothing sent, and the visitor's next message carries it.
    /// </summary>
    private void MarkPiece(PageArea piece) => Piece = piece;

    /// <summary>The chip closed: the piece is let go, its ring taken off the page.</summary>
    private async Task ClearPieceAsync()
    {
        Piece = null;
        if (_watch is not null) await _watch.ClearAsync();
    }

    /// <summary>The site's parts' focuses (F127.7), if it names any.</summary>
    private SiteFocuses? Focuses => Services.GetService<SiteFocuses>();

    /// <summary>The page the visitor is on, without the place on it.</summary>
    private string PageAddress => Addresses?.Read(Nav.Uri)?.Page ?? new Uri(Nav.Uri).AbsolutePath;

    /// <summary>
    /// Asks the API for the rates and the display currency once, so a turn's cost shows in the site's currency, not as
    /// charged (FX80, Louis: "cost in rand"); the chat page does the same through its currency switcher. Then the
    /// talk this browser saved is taken up (F151.6), so a reload carries on where the visitor was.
    /// </summary>
    protected override async Task OnInitializedAsync()
    {
        await Currency.LoadAsync();
        await Runner.ResumeAsync();
    }

    /// <summary>
    /// The widget goes: it leaves the guide's line first, so another widget answers even if the watch's stop fails,
    /// then stops watching its place and listening to everything.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        _answerer.Dispose();
        await _place.DisposeAsync();
        Runner.Changed -= OnRunnerChanged;
        Currency.Changed -= Redraw;
        if (_module is not null) await _module.DisposeAsync();
    }

    /// <summary>
    /// Sends the message, with the page the visitor is reading when this page hasn't gone with a message yet (F115):
    /// read at send time, so it is the page as rendered, not the one before a move. Every message carries the section
    /// on their screen (F118, Louis: "see it did not know where I was") and the card open there (FX106), so "this" is
    /// what they look at; a later one from the same page carries only those, so the page's words go once.
    /// </summary>
    private async Task SendAsync()
    {
        var inView = await Module.InvokeAsync<PageArea?>("inView");
        var open = await Module.InvokeAsync<PageArea?>("openCard");
        string here = PageAddress;
        Page? page = null;
        if (_kept.PageSentFor != here)
        {
            page = (await Module.InvokeAsync<Page?>("pageText"))?.Seen(inView, open);
            _kept.PageSentFor = here;
        }
        else if (inView is not null || open is not null || Piece is not null)
        {
            page = new Page(here, "", "", [], inView, open);
        }

        // The part of the site the page is in, and the piece the visitor selected on it (F127.7).
        if (page is not null && Focuses is { } focuses) page = page with { Focus = focuses.Of(here) };
        if (page is not null && Piece is not null) page = page with { Selected = Piece };
        // Every place by its own address (ADR 0107), so the guide names what it sends the visitor to as it reads it.
        Runner.Page = page is not null && Addresses is { } addresses
            ? GuidePlaces.Addressed(page, addresses, here)
            : page;
        // The pages of the agents' windows on screen, so an ask to one of them sends it its page (FX134).
        if (Windows is { } windows) Runner.Windows = await windows.PagesAsync();
        await Runner.SendAsync();
        // The server let the talk's session go: the question is asked again in a new talk (F151.6).
        if (_kept.QuestionToAskAgain() is not { } question) return;

        Runner.Draft = question;
        await SendAsync();
    }

    private Task<string> OpenSessionAsync() => Api.CreateSessionAsync(Toolsets,
        identity: string.IsNullOrWhiteSpace(Identity) ? null : Identity);

    /// <summary>Opens or folds the panel; a panel that opens again comes as it first did.</summary>
    private void Toggle()
    {
        Open = !Open;
        Size = ChatWindowSize.Normal;
    }

    /// <summary>What the panel adds: its size, as the styles read it (F127.2), or its place's when docked.</summary>
    private string PanelState => WidgetLook.PanelOf(Standing, Size);

    /// <summary>What the round button adds for its layout.</summary>
    private string ButtonPlace => WidgetLook.ButtonOf(Standing);

    private void Redraw() => InvokeAsync(StateHasChanged);
}
