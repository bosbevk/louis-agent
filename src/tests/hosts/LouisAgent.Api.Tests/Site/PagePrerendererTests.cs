using LouisAgent.Api.Contracts.Site;
using LouisAgent.Api.Site.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace LouisAgent.Api.Tests.Site;

/// <summary>
/// The framework renders a site's page to HTML on the server, so a search engine that runs no script gets the page's
/// own title, description and words: the page beside a head outlet, its scripts never run, the site's files at hand.
/// </summary>
public class PagePrerendererTests
{
    private static readonly Uri Address = new("https://site.test/proof");

    /// <summary>A page as a site writes one: its title and description in the head, its words in the body.</summary>
    private sealed class SamplePage : ComponentBase
    {
        [Inject] private NavigationManager Navigation { get; set; } = null!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<PageTitle>(0);
            builder.AddComponentParameter(1, "ChildContent",
                (RenderFragment)(b => b.AddContent(0, "Measured · site")));
            builder.CloseComponent();
            builder.OpenComponent<HeadContent>(2);
            builder.AddComponentParameter(3, "ChildContent", (RenderFragment)(b =>
                b.AddMarkupContent(0, "<meta name=\"description\" content=\"Every number from the ledger.\" />" +
                                      "<script type=\"application/ld+json\">{\"@type\":\"WebSite\"}</script>")));
            builder.CloseComponent();
            builder.AddMarkupContent(4, $"<h2>Every number</h2><p>Served at {Navigation.Uri}</p>");
        }
    }

    /// <summary>A page whose description and structured data come from two components, each with a head.</summary>
    private sealed class TwoHeadsPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<HeadContent>(0);
            builder.AddComponentParameter(1, "ChildContent", (RenderFragment)(b =>
                b.AddMarkupContent(0, "<meta name=\"description\" content=\"Every number from the ledger.\" />")));
            builder.CloseComponent();
            builder.OpenComponent<HeadContent>(2);
            builder.AddComponentParameter(3, "ChildContent", (RenderFragment)(b =>
                b.AddMarkupContent(0, "<script type=\"application/ld+json\">{\"@type\":\"WebSite\"}</script>")));
            builder.CloseComponent();
        }
    }

    /// <summary>A page that fails while it renders.</summary>
    private sealed class BrokenPage : ComponentBase
    {
        protected override void OnInitialized() => throw new InvalidOperationException("broken");
    }

    private static PagePrerenderer Prerenderer() => new(_ => { }, new NullFileProvider());

    /// <summary>
    /// The page comes out with its own title and description, and its words in the body, never its head.
    /// </summary>
    [Test]
    public async Task APage_RendersWithItsHeadAndWords()
    {
        var page = await Prerenderer().RenderAsync(typeof(SamplePage), Address);

        Assert.That(page, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(page!.Title, Is.EqualTo("Measured · site"));
            Assert.That(page.Description, Is.EqualTo("Every number from the ledger."));
            Assert.That(page.Body, Does.Contain("<h2>Every number</h2>"));
            Assert.That(page.Body, Does.Not.Contain("<title>").And.Not.Contain("name=\"description\""));
            Assert.That(page.Schemas,
                Is.EqualTo(new[] { "<script type=\"application/ld+json\">{\"@type\":\"WebSite\"}</script>" }),
                "its structured data comes out of the head whole");
        });
    }

    /// <summary>
    /// Blazor keeps only the last head a page writes, so a second one pushes the description out and the page would be
    /// served as the plain shell: why a page writes its whole head through the framework's one <c>PageHead</c>.
    /// </summary>
    [Test]
    public async Task TwoHeads_OnlyTheLastReachesTheHead()
    {
        var page = await Prerenderer().RenderAsync(typeof(TwoHeadsPage), Address);

        Assert.Multiple(() =>
        {
            Assert.That(page!.Description, Is.Empty, "the first head is gone");
            Assert.That(page.Schemas, Has.Count.EqualTo(1), "the last head is kept");
        });
    }

    /// <summary>A page that asks where it is gets the address it is served at.</summary>
    [Test]
    public async Task APage_KnowsItsAddress()
    {
        var page = await Prerenderer().RenderAsync(typeof(SamplePage), Address);

        Assert.That(page!.Body, Does.Contain("Served at https://site.test/proof"));
    }

    /// <summary>A page that throws gives nothing, so the host serves the plain shell instead of an error.</summary>
    [Test]
    public async Task ABrokenPage_GivesNothing()
    {
        Assert.That(await Prerenderer().RenderAsync(typeof(BrokenPage), Address), Is.Null);
    }

    /// <summary>The site's own services reach the page.</summary>
    [Test]
    public async Task TheSitesServices_ReachThePage()
    {
        var prerenderer = new PagePrerenderer(services => services.AddSingleton(new SiteWord("from the site")),
            new NullFileProvider());

        var page = await prerenderer.RenderAsync(typeof(WordPage), Address);

        Assert.That(page!.Body, Does.Contain("from the site"));
    }

    /// <summary>A page that reads one of the site's own files gets it from the web root the host names.</summary>
    [Test]
    public async Task ThePagesSiteFiles_AreReadFromTheWebRoot()
    {
        string root = Path.Combine(Path.GetTempPath(), $"prerender-files-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "evals"));
        await File.WriteAllTextAsync(Path.Combine(root, "evals", "guide.json"), "a published run");
        using var webRoot = new PhysicalFileProvider(root);

        var page = await new PagePrerenderer(_ => { }, webRoot).RenderAsync(typeof(FilePage), Address);

        Assert.That(page, Is.Not.Null, "the page renders with the site's files");
        Assert.That(page!.Body, Does.Contain("a published run"));
        Directory.Delete(root, recursive: true);
    }

    /// <summary>A service a site registers.</summary>
    private sealed record SiteWord(string Text);

    /// <summary>A page that shows a service of the site's.</summary>
    private sealed class WordPage : ComponentBase
    {
        [Inject] private SiteWord Word { get; set; } = null!;

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Word.Text);
    }

    /// <summary>A page that shows the text of one of the site's own files.</summary>
    private sealed class FilePage : ComponentBase
    {
        private string _text = "";

        [Inject] private ISiteFiles Files { get; set; } = null!;

        /// <summary>Reads the file before the page is drawn.</summary>
        protected override async Task OnInitializedAsync()
        {
            await using var stream = await Files.OpenReadAsync("evals/guide.json");
            using var reader = new StreamReader(stream!);
            _text = await reader.ReadToEndAsync();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, _text);
    }
}
