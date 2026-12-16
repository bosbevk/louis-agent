using LouisAgent.Web.Controls.Now;
using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Now;
using LouisAgent.Web.Now.Phases;
using LouisAgent.Web.Words;

namespace LouisAgent.Web.Tests.Controls.Now;

/// <summary>
/// The now board draws a report: what we are busy with as tiles, each with its badge, its id and the day it was last
/// worked on, and its parts bar, beside what landed lately, newest day first, each day's headlines and its chips, and
/// under both the roadmap's milestones. In a band it draws only the first three tiles.
/// </summary>
public class NowBoardTests
{
    /// <summary>
    /// A report as a host reads it, its days given oldest first, so the board has to put the newest on top itself.
    /// Three pieces name their parts, and one piece in each phase names none.
    /// </summary>
    private static readonly NowReport Sample = new(
        new DateTimeOffset(2026, 11, 22, 12, 10, 0, TimeSpan.Zero),
        [
            new BusyItem("F169", "The framework's site, as the design review picked it", new DateOnly(2026, 11, 22),
                7, 7, WorkPhase.Now),
            new BusyItem("F151", "Two themes a visitor picks between", new DateOnly(2026, 11, 20), 5, 8, WorkPhase.Now),
            new BusyItem("CL68", "Agents and their subagents", new DateOnly(2026, 11, 22), 1, 3, WorkPhase.Cleanups),
            new BusyItem("F171", "The bill checker", new DateOnly(2026, 11, 22), 0, 0, WorkPhase.Now),
            new BusyItem("F158", "A second site on the framework", new DateOnly(2026, 11, 21), 0, 0, WorkPhase.Next),
            new BusyItem("CL66", "The docs' pictures redrawn", new DateOnly(2026, 11, 21), 0, 0, WorkPhase.Later),
            new BusyItem("CL34", "One reader for the settings", new DateOnly(2026, 11, 20), 0, 0, WorkPhase.Cleanups),
            new BusyItem("FX61", "A slow page found and fixed", new DateOnly(2026, 11, 20), 0, 0, WorkPhase.Fixes),
            new BusyItem("FX252", "A failure seen once", new DateOnly(2026, 11, 19), 0, 0, WorkPhase.Waiting)
        ],
        [
            new ShippedDay(new DateOnly(2026, 11, 20), [new ShippedItem("F166.1", "The framework's parts moved")], 3),
            new ShippedDay(new DateOnly(2026, 11, 22),
            [
                new ShippedItem("F169.7", "The sequence drawn for a phone"),
                new ShippedItem("F169.4", "Flat has no depth")
            ], 5),
            new ShippedDay(new DateOnly(2026, 11, 21),
                [new ShippedItem("F167", "Every project named for its namespace")], 1)
        ],
        [
            new Milestone(3, "The bill checker", "Around mid-February 2027"),
            new Milestone(2, "Agents that build things", "Around 2027-01-25")
        ])
    { CurrentMilestone = new Milestone(1, "The engine and the API", "Around 2026-12-21") };

    /// <summary>The heading over the sample's busy work, in the framework's words.</summary>
    private const string BusyTitle = "Busy with The engine and the API, expected around 2026-12-21";

    /// <summary>The board drawn from the sample, whole or in a band, its parts with addresses when asked.</summary>
    private static IRenderedComponent<NowBoard> Board(BunitContext ctx, bool inABand = false,
        bool partsHaveAddresses = false) =>
        ctx.Render<NowBoard>(parameters => parameters
            .Add(board => board.Report, Sample)
            .Add(board => board.InABand, inABand)
            .Add(board => board.PartsHaveAddresses, partsHaveAddresses));

    /// <summary>
    /// On a page that asks, each of the board's three parts is a place with its own address: the page's and the
    /// part's id, so <c>/now/busy</c>, <c>/now/shipped</c> and <c>/now/ahead</c> open on that part.
    /// </summary>
    [Test]
    public void EachPart_CarriesItsAddress_WhenThePageAsks()
    {
        using var ctx = new BunitContext();

        var places = Board(ctx, partsHaveAddresses: true).FindAll("section[id]").Select(part => part.Id);

        Assert.That(places, Is.EqualTo(new[] { "busy", "shipped", "ahead" }));
    }

    /// <summary>A board whose page doesn't ask gives no part an address, so it never claims one its page has.</summary>
    [Test]
    public void WithoutBeingAsked_NoPartCarriesAnAddress()
    {
        using var ctx = new BunitContext();

        Assert.That(Board(ctx).FindAll("section[id]"), Is.Empty);
    }

    /// <summary>
    /// In a band the board shows only a taste of the busy work, so no part carries an address, even when asked: the
    /// band's own section is the place, and an address for what it hides would open on nothing.
    /// </summary>
    [Test]
    public void InABand_NoPartCarriesAnAddress()
    {
        using var ctx = new BunitContext();

        Assert.That(Board(ctx, inABand: true, partsHaveAddresses: true).FindAll("section[id]"), Is.Empty);
    }

    /// <summary>
    /// Every busy piece of work is a tile with its headline, its badge, its id and day, and a bar when it names
    /// parts. The badge of a piece that names parts counts them; one that names none says its phase.
    /// </summary>
    [Test]
    public void TheBoard_DrawsATileForEachBusyPiece()
    {
        using var ctx = new BunitContext();

        var tiles = Board(ctx).FindAll(".now-busy article");

        Assert.Multiple(() =>
        {
            Assert.That(tiles.Select(tile => tile.QuerySelector("h3")!.TextContent),
                Is.EqualTo(new[]
                {
                    "The framework's site, as the design review picked it", "Two themes a visitor picks between",
                    "Agents and their subagents", "The bill checker", "A second site on the framework",
                    "The docs' pictures redrawn", "One reader for the settings", "A slow page found and fixed",
                    "A failure seen once"
                }));
            Assert.That(tiles.Select(tile => tile.QuerySelector(".tile-status")!.TextContent),
                Is.EqualTo(new[]
                {
                    "7 of 7 parts in", "5 of 8 parts in", "1 of 3 parts in", "Now", "Next", "Later", "A cleanup",
                    "A fix", "Waiting"
                }));
            Assert.That(tiles[0].QuerySelector("p")!.TextContent, Is.EqualTo("F169, last worked on 22 Nov"));
            Assert.That(tiles[1].QuerySelector(".tile-parts")!.GetAttribute("aria-valuetext"),
                Is.EqualTo("5 of 8 parts in"));
            Assert.That(tiles[3].QuerySelector(".tile-parts"), Is.Null);
        });
    }

    [Test]
    public void TheBoard_ShowsCurrentDetailAndSomeFixNotes()
    {
        using var ctx = new BunitContext();
        var report = Sample with
        {
            Busy =
            [
                new BusyItem("F42", "Safety and audit", new DateOnly(2026, 11, 22), 2, 9,
                    WorkPhase.Now, "F42.3.2 is next")
            ],
            Shipped =
            [
                new ShippedDay(new DateOnly(2026, 11, 22),
                    [new ShippedItem("FX407", "The fix", "The wording was out of date.", true)], 11)
            ]
        };

        var board = ctx.Render<NowBoard>(parameters => parameters.Add(component => component.Report, report));

        Assert.Multiple(() =>
        {
            Assert.That(board.Find(".now-busy article").TextContent, Does.Contain("F42.3.2 is next"));
            Assert.That(board.Find(".now-shipped").TextContent, Does.Contain("A few fixes"));
            Assert.That(board.Find(".now-shipped").TextContent, Does.Contain("The wording was out of date."));
            Assert.That(board.FindAll(".now-shipped .tag").Select(tag => tag.TextContent),
                Does.Contain("11 fixes"));
        });
    }

    /// <summary>
    /// A piece that names no parts and has no phase the reader knew draws no badge, rather than a plan made
    /// up, and no bar.
    /// </summary>
    [Test]
    public void APieceWithNoPartsAndNoPhase_DrawsNoBadge()
    {
        using var ctx = new BunitContext();
        var unknown = new BusyItem("F900", "A piece of unknown phase", new DateOnly(2026, 11, 22), 0, 0, null);
        var report = Sample with { Busy = [unknown] };

        var tile = ctx.Render<NowBoard>(parameters => parameters.Add(board => board.Report, report))
            .Find(".now-busy article");

        Assert.Multiple(() =>
        {
            Assert.That(tile.QuerySelector(".tile-status"), Is.Null);
            Assert.That(tile.QuerySelector(".tile-parts"), Is.Null);
        });
    }

    /// <summary>
    /// A piece with no work lately draws its id alone, with no day: the board never says a day nobody worked on it.
    /// </summary>
    [Test]
    public void APieceWithNoWorkLately_DrawsItsIdWithNoDay()
    {
        using var ctx = new BunitContext();
        var waiting = new BusyItem("FX305", "A chat answers only to who opened it", null, 0, 0, WorkPhase.Now);
        var report = Sample with { Busy = [waiting] };

        var tile = ctx.Render<NowBoard>(parameters => parameters.Add(board => board.Report, report))
            .Find(".now-busy article");

        Assert.That(tile.QuerySelector("p")!.TextContent, Is.EqualTo("FX305"));
    }

    /// <summary>What landed is drawn day by day, the newest day first, each day's headlines with their ids.</summary>
    [Test]
    public void TheBoard_DrawsTheShippedDays_NewestFirst()
    {
        using var ctx = new BunitContext();

        var days = Board(ctx).FindAll(".now-shipped .timeline-entry");

        Assert.Multiple(() =>
        {
            Assert.That(days.Select(day => day.QuerySelector(".when")!.TextContent.Trim()),
                Is.EqualTo(new[] { "22 Nov 2026", "21 Nov 2026", "20 Nov 2026" }));
            Assert.That(days[0].QuerySelectorAll("li").Select(item => item.TextContent),
                Is.EqualTo(new[] { "The sequence drawn for a phone F169.7", "Flat has no depth F169.4" }));
        });
    }

    /// <summary>
    /// What landed stands in one tray under its title, so a theme with depth draws it as one card and a theme
    /// without leaves it on the page.
    /// </summary>
    [Test]
    public void TheShippedDays_StandInOneTray_UnderTheirTitle()
    {
        using var ctx = new BunitContext();

        var shipped = Board(ctx).Find(".now-shipped");
        var trays = shipped.QuerySelectorAll(".now-shipped-tray");

        Assert.Multiple(() =>
        {
            Assert.That(trays, Has.Length.EqualTo(1));
            Assert.That(trays.Single().QuerySelectorAll(".timeline-entry"), Has.Length.EqualTo(3));
            Assert.That(trays.Single().QuerySelector("h2"), Is.Null, "the title stands over the tray");
        });
    }

    /// <summary>Under each day's headlines its chips count what shipped and the fixes, one fix said as one.</summary>
    [Test]
    public void EachShippedDay_HasItsChips()
    {
        using var ctx = new BunitContext();

        var days = Board(ctx).FindAll(".now-shipped .timeline-entry");

        Assert.That(days.Select(day => day.QuerySelectorAll(".tag").Select(tag => tag.TextContent).ToArray()),
            Is.EqualTo(new[]
            {
                new[] { "2 shipped", "5 fixes" }, new[] { "1 shipped", "1 fix" }, new[] { "1 shipped", "3 fixes" }
            }));
    }

    /// <summary>
    /// Where it's going is drawn under both columns as numbered steps, the roadmap's milestones in their order, each
    /// with when it is expected in the roadmap's own words.
    /// </summary>
    [Test]
    public void TheBoard_DrawsTheMilestones_InOrder()
    {
        using var ctx = new BunitContext();

        var ahead = Board(ctx).Find(".now-ahead");

        Assert.Multiple(() =>
        {
            Assert.That(ahead.ClassList, Does.Contain("col-12").And.Not.Contain("col-lg-6"));
            Assert.That(ahead.QuerySelector("h2")!.TextContent, Is.EqualTo("Where it's going"));
            Assert.That(ahead.QuerySelectorAll(".steps .step-number").Select(number => number.TextContent),
                Is.EqualTo(new[] { "1", "2" }));
            Assert.That(ahead.QuerySelectorAll(".steps .step-words").Select(words => words.TextContent),
                Is.EqualTo(new[]
                {
                    "Agents that build things. Around 2027-01-25.", "The bill checker. Around mid-February 2027."
                }));
        });
    }

    /// <summary>
    /// The busy heading names the milestone the busy work belongs to, and when it is expected; a report with no
    /// current milestone heads it only with "Busy with".
    /// </summary>
    [Test]
    public void TheBusyHeading_NamesTheCurrentMilestone()
    {
        using var ctx = new BunitContext();

        var named = Board(ctx).Find(".now-busy h2").TextContent;
        var unnamed = ctx.Render<NowBoard>(parameters => parameters
                .Add(board => board.Report, Sample with { CurrentMilestone = null }))
            .Find(".now-busy h2").TextContent;

        Assert.Multiple(() =>
        {
            Assert.That(named, Is.EqualTo(BusyTitle));
            Assert.That(unnamed, Is.EqualTo("Busy with"));
        });
    }

    /// <summary>
    /// In a band the board draws only the first three busy tiles, nothing of what shipped and no milestones.
    /// </summary>
    [Test]
    public void InABand_TheBoardDrawsOnlyTheFirstThreeTiles()
    {
        using var ctx = new BunitContext();

        var board = Board(ctx, inABand: true);

        Assert.Multiple(() =>
        {
            Assert.That(board.FindAll("article h3").Select(title => title.TextContent),
                Is.EqualTo(new[]
                {
                    "The framework's site, as the design review picked it", "Two themes a visitor picks between",
                    "Agents and their subagents"
                }));
            Assert.That(board.FindAll(".timeline-entry"), Is.Empty);
            Assert.That(board.FindAll(".steps"), Is.Empty);
        });
    }

    /// <summary>A board given no words of a site's says the framework's own.</summary>
    [Test]
    public void WithNoWords_TheBoardSaysTheFrameworks()
    {
        using var ctx = new BunitContext();

        var cut = Board(ctx);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("h2").Select(title => title.TextContent),
                Is.EqualTo(new[]
                {
                    BusyTitle, NowWords.Words[NowPart.ShippedTitle], NowWords.Words[NowPart.AheadTitle]
                }));
            Assert.That(cut.Find(".now-busy .tile-status").TextContent, Is.EqualTo("7 of 7 parts in"));
        });
    }

    [Test]
    public void WithGitHubActivityUnavailable_TheWholeBoardExplainsThePartialReport()
    {
        using var ctx = new BunitContext();
        var report = Sample with { GitHubActivityAvailable = false };

        var notice = ctx.Render<NowBoard>(parameters => parameters.Add(board => board.Report, report))
            .Find("[role='status']");
        var band = ctx.Render<NowBoard>(parameters => parameters
            .Add(board => board.Report, report)
            .Add(board => board.InABand, true));

        Assert.Multiple(() =>
        {
            Assert.That(notice.TextContent, Does.Contain("only shows published work"));
            Assert.That(band.FindAll("[role='status']"), Is.Empty);
        });
    }

    /// <summary>
    /// A site's words replace the framework's, in the headings and in the phrases the board fills in.
    /// </summary>
    [Test]
    public void WithASitesWords_TheBoardSaysThose()
    {
        using var ctx = new BunitContext();
        var sites = PartWords<NowPart, string>.Of(part => part switch
        {
            NowPart.BusyTitle => "On the bench",
            NowPart.ShippedTitle => "Out the door",
            NowPart.AheadTitle => "Up the road",
            NowPart.PartsIn => "{0} done of {1}",
            NowPart.Fixes => "{0} repairs",
            _ => NowWords.Words[part]
        });

        var cut = ctx.Render<NowBoard>(parameters => parameters
            .Add(board => board.Report, Sample)
            .Add(board => board.Words, sites));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("h2").Select(title => title.TextContent),
                Is.EqualTo(new[]
                {
                    "On the bench The engine and the API, expected around 2026-12-21", "Out the door", "Up the road"
                }));
            Assert.That(cut.Find(".now-busy .tile-status").TextContent, Is.EqualTo("7 done of 7"));
            Assert.That(cut.Find(".now-shipped .tag-list").TextContent, Does.Contain("5 repairs"));
        });
    }

    /// <summary>
    /// Every key of the board's words is one the board says, so a site that replaces any of them sees its words on
    /// the page: each part, marked alone, reaches the board drawn from the sample.
    /// </summary>
    [Test]
    public void EveryPartOfTheWords_IsOneTheBoardSays()
    {
        using var ctx = new BunitContext();
        var shipped = Sample.Shipped.ToArray();
        shipped[0] = shipped[0] with
        {
            Items = [.. shipped[0].Items, new ShippedItem("FX900", "A sample fix", IsFix: true)]
        };
        var described = new Milestone(9, "A sample milestone", "Around 2027-03-01", "A sample description");
        var report = Sample with
        {
            GitHubActivityAvailable = false,
            Shipped = shipped,
            Milestones = [.. Sample.Milestones, described]
        };

        var unsaid = Enum.GetValues<NowPart>().Where(marked =>
        {
            string mark = $"marked {marked}";
            var words = PartWords<NowPart, string>.Of(part => part == marked ? mark : NowWords.Words[part]);
            var cut = ctx.Render<NowBoard>(parameters => parameters
                .Add(board => board.Report, report)
                .Add(board => board.Words, words));
            return !cut.Find(".now-board").TextContent.Contains(mark);
        });

        Assert.That(unsaid, Is.Empty);
    }

    /// <summary>The whole board's markup is pinned, so a change to how it draws is seen in its diff.</summary>
    [Test]
    public void TheBoard_MatchesItsGolden()
    {
        using var ctx = new BunitContext();

        Snapshots.Match("Controls/Now/NowBoard.html", Board(ctx).Markup);
    }
}
