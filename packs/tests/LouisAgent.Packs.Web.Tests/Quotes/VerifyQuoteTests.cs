using LouisAgent.Core.Config.Limits;
using System.Net;
using System.Text;
using LouisAgent.Abstractions.Web.Rendering;
using LouisAgent.Core.Web;
using LouisAgent.Core.Web.Fetching;
using LouisAgent.Packs.Web.Quotes;
using LouisAgent.Core.Web.Rendering;

namespace LouisAgent.Packs.Web.Tests.Quotes;

/// <summary>
/// A lookup agent's price is used only when its quote is on the page. The check is code, no model: the page is fetched
/// through the SSRF guard, compared with whitespace collapsed and case folded, and the answer is found, not found,
/// empty or failed. A price is checked against its product: right after the product's name.
/// </summary>
public class VerifyQuoteTests
{
    /// <summary>The product page's address.</summary>
    private const string Url = "https://www.checkers.co.za/p/beef-mince-500g";

    /// <summary>The product the page shows.</summary>
    private const string Beef = "Checkers Beef Mince 500g";

    /// <summary>A product page with its price split across tags and a unit price outside its main part.</summary>
    private const string ProductHtml = """
                                       <html><head><title>Beef Mince 500g | Checkers</title></head>
                                       <body>
                                         <nav><a href="/">Home</a></nav>
                                         <main>
                                           <h1>Checkers Beef Mince   500g</h1>
                                           <div class="price"><span>R</span><span>35.99</span></div>
                                           <p>Price&nbsp;valid until 20 Oct</p>
                                         </main>
                                         <footer><span class="unit">Unit price R71.98/kg</span></footer>
                                       </body></html>
                                       """;

    /// <summary>A shop's list page's address.</summary>
    private const string ListUrl = "https://www.pnp.co.za/c/eggs-dairy";

    /// <summary>A list where two products share a price, so a price alone says nothing about which.</summary>
    private const string ListHtml = """
                                    <html><body><main><ul>
                                      <li><h3>PnP Large Eggs 6 Pack</h3><span class="price">R22.99</span><a>Add to trolley</a></li>
                                      <li><h3>PnP Salted Butter 500g</h3><span class="price">R54.99</span><a>Add to trolley</a></li>
                                      <li><h3>PnP Full Cream Milk 2L</h3><span class="price">R22.99</span><a>Add to trolley</a></li>
                                    </ul></main></body></html>
                                    """;

    /// <summary>A list on special: an old price or a saving sits between a product's name and its price.</summary>
    private const string SpecialsHtml = """
                                        <html><body><main><ul>
                                          <li><h3>PnP Large Eggs 6 Pack</h3><span>Was R29.99</span><span class="price">R22.99</span></li>
                                          <li><h3>PnP Salted Butter 500g</h3><span>Save R7.00</span><span class="price">R54.99</span></li>
                                          <li><h3>PnP Full Cream Milk 2L</h3><span class="price">R22.99</span></li>
                                        </ul></main></body></html>
                                        """;

    /// <summary>
    /// A list with a badge right before a price, which tags stripped with nothing between them would join to it.
    /// </summary>
    private const string BadgeHtml = """
                                     <html><body><main><ul>
                                       <li><h3>PnP Large Eggs 6 Pack</h3><span class="price">R22.99</span></li>
                                       <li><h3>PnP Salted Butter 500g</h3><span>New</span><span class="price">R54.99</span></li>
                                       <li><h3>PnP Full Cream Milk 2L</h3><span class="price">R22.99</span></li>
                                     </ul></main></body></html>
                                     """;

    /// <summary>A DNS that finds every host at one public address, so the guard lets each request through.</summary>
    private static Task<IPAddress[]> PublicDns(string host, CancellationToken _) =>
        Task.FromResult(new[] { IPAddress.Parse("93.184.216.34") });

    /// <summary>A 200 answer with this page.</summary>
    private static HttpResponseMessage Html(string html) =>
        new(HttpStatusCode.OK) { Content = new StringContent(html, Encoding.UTF8, "text/html") };

    /// <summary>
    /// The quote tools on a web that answers as told, with today's web limits and the renderer given.
    /// </summary>
    private static QuoteTools Tools(Func<HttpRequestMessage, HttpResponseMessage> respond,
        IPageRenderer? renderer = null,
        Func<string, CancellationToken, Task<IPAddress[]>>? dns = null) =>
        new(new PageFetcher(new WebLimits(), new StubHandler(respond), dns ?? PublicDns), renderer);

    /// <summary>
    /// A page as a shop sends it: a menu, a footer, and the product drawn later by scripts, so some text is there but
    /// none of the product's.
    /// </summary>
    private static string ShellPage()
    {
        string scripts =
            string.Concat(Enumerable.Repeat("<script>window.__state={\"product\":{\"id\":1}};render();</script>", 600));
        return $"""
            <html><head><title>Eskort Streaky Bacon 200g | PnP</title></head><body><nav><a href="/">Home</a><a href="/food">Food</a><a href="/cart">Cart</a></nav><div id="app">Loading…</div>{scripts}<footer>Copyright Pick n Pay. Terms. Privacy. Contact us.</footer></body></html>
            """;
    }

    /// <summary>
    /// A renderer that answers with the text given, counting its calls and keeping the token it was given.
    /// </summary>
    private sealed class FakeRenderer(string text) : IPageRenderer
    {
        /// <summary>How often it was asked to render.</summary>
        public int Calls { get; private set; }

        /// <summary>The token of the last render.</summary>
        public CancellationToken Token { get; private set; }

        /// <summary>What the tools call it.</summary>
        public string Name => "fake";

        /// <summary>Counts the call, keeps the token, and answers with its text.</summary>
        public Task<RenderedPage> RenderAsync(Uri url, CancellationToken cancellationToken = default)
        {
            Calls++;
            Token = cancellationToken;
            return Task.FromResult(new RenderedPage(url.ToString(), text));
        }
    }

    /// <summary>
    /// The turn's token reaches the renderer from ReadRenderedPage, so a cancelled turn lets its browser page go;
    /// Microsoft.Extensions.AI fills a token parameter and leaves it out of the tool's schema.
    /// </summary>
    [Test]
    public async Task ReadRenderedPage_HandsTheTurnsCancellationToTheRenderer()
    {
        var renderer = new FakeRenderer("R22.99");
        using var turn = new CancellationTokenSource();

        // The same renderer serves WebTools.ReadRenderedPage; the token reaches it the same way.
        var web = new WebTools(new FakeWeb.FakeSearch(),
            new PageFetcher(new WebLimits(), new StubHandler(_ => Html("")), PublicDns),
            renderer);
        await web.ReadRenderedPage("https://www.pnp.co.za/p/1", cancellationToken: turn.Token);

        Assert.That(renderer.Token, Is.EqualTo(turn.Token));
    }

    /// <summary>The turn's token reaches the renderer from VerifyQuote too.</summary>
    [Test]
    public async Task VerifyQuote_HandsTheTurnsCancellationToTheRenderer()
    {
        var renderer = new FakeRenderer("Beef mince R59.99");
        using var turn = new CancellationTokenSource();

        await Tools(_ => Html("<html><body><div id=\"app\"></div></body></html>"), renderer)
            .VerifyQuote("https://www.pnp.co.za/p/1", "R59.99", "Beef mince", cancellationToken: turn.Token);

        Assert.That(renderer.Calls, Is.EqualTo(1), "an empty page is rendered");
        Assert.That(renderer.Token, Is.EqualTo(turn.Token));
    }

    /// <summary>A quote on the page is found, with the page's address.</summary>
    [Test]
    public async Task AQuoteOnThePage_IsFound()
    {
        string result = await Tools(_ => Html(ProductHtml)).VerifyQuote(Url, "Price valid until 20 Oct");

        Assert.That(result, Does.StartWith("Found:").And.Contain(Url));
    }

    /// <summary>A quote that isn't there is not found, and the value is said to be unconfirmed.</summary>
    [Test]
    public async Task AQuoteThatIsntThere_IsNotFound_AndSaysTheValueIsUnconfirmed()
    {
        string result = await Tools(_ => Html(ProductHtml)).VerifyQuote(Url, "Beef Mince R29.99");

        Assert.That(result, Does.StartWith("Not found:").And.Contain("unconfirmed"));
    }

    /// <summary>
    /// A small model copies a quote with its own spacing, case and quote marks, and a price per kilo can sit outside
    /// the main part: none of that stops a match.
    /// </summary>
    [TestCase("checkers beef mince 500g")]
    [TestCase("  CHECKERS   Beef\nMince 500G ")]
    [TestCase("\"Price valid until 20 Oct\"")]
    [TestCase("unit price R71.98/kg")]
    public async Task SpacingCaseQuotesAndThePagesOtherParts_DontMatter(string quote)
    {
        string result = await Tools(_ => Html(ProductHtml)).VerifyQuote(Url, quote);

        Assert.That(result, Does.StartWith("Found:"), quote);
    }

    /// <summary>A page that doesn't load is an error that says its status.</summary>
    [Test]
    public async Task APageThatDoesntLoad_IsAnErrorWithItsStatus()
    {
        string result = await Tools(_ => new HttpResponseMessage(HttpStatusCode.NotFound))
            .VerifyQuote(Url, "R35.99", Beef);

        Assert.That(result, Does.StartWith("Error:").And.Contain("404"));
    }

    /// <summary>
    /// A page drawn by JavaScript, which a fetch reads as empty, is checked on what the renderer sees a browser show.
    /// </summary>
    [Test]
    public async Task AJavaScriptPage_IsCheckedOnItsRenderedText()
    {
        var renderer = new FakeRenderer("Beef Mince 500g\nR35.99\nAdd to cart");

        string result =
            await Tools(_ => Html("<html><body><div id=\"app\"></div><script>load()</script></body></html>"), renderer)
                .VerifyQuote(Url, "R35.99", "Beef Mince 500g");

        Assert.That(result, Does.StartWith("Found:"));
        Assert.That(renderer.Calls, Is.EqualTo(1));
    }

    /// <summary>An empty page with no renderer says it can't be checked, and the value is unconfirmed.</summary>
    [Test]
    public async Task AnEmptyPageWithNoRenderer_SaysItCantBeChecked()
    {
        string result = await Tools(_ => Html("<html><body><div id=\"app\"></div></body></html>"))
            .VerifyQuote(Url, "R35.99", Beef);

        Assert.That(result, Does.StartWith("Page empty:").And.Contain("unconfirmed"));
    }

    /// <summary>
    /// A page with text is never rendered: rendering is slow and, with Tavily, costs a credit, so only an empty page
    /// is.
    /// </summary>
    [Test]
    public async Task APageWithText_IsNeverRendered()
    {
        var renderer = new FakeRenderer("R35.99");

        await Tools(_ => Html(ProductHtml), renderer).VerifyQuote(Url, "R12.00", Beef);

        Assert.That(renderer.Calls, Is.Zero);
    }

    /// <summary>A private address is refused before any request is sent.</summary>
    [Test]
    public async Task APrivateAddress_IsRefused_WithoutARequest()
    {
        int requests = 0;
        string result = await Tools(_ =>
            {
                requests++;
                return Html(ProductHtml);
            }, dns: (_, _) => Task.FromResult(new[] { IPAddress.Parse("10.0.0.5") }))
            .VerifyQuote("https://intranet.test/prices", "R35.99", Beef);

        Assert.That(result, Does.StartWith("Error:"));
        Assert.That(requests, Is.Zero);
    }

    /// <summary>An empty quote is refused before any request is sent.</summary>
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("\"\"")]
    public async Task AnEmptyQuote_IsRefused_WithoutARequest(string quote)
    {
        int requests = 0;
        string result = await Tools(_ =>
        {
            requests++;
            return Html(ProductHtml);
        }).VerifyQuote(Url, quote);

        Assert.That(result, Does.StartWith("Error:"));
        Assert.That(requests, Is.Zero);
    }

    /// <summary>An address that isn't http or https is refused.</summary>
    [Test]
    public async Task ANonHttpUrl_IsRefused() =>
        Assert.That(await Tools(_ => Html(ProductHtml)).VerifyQuote("file:///etc/passwd", "root"),
            Does.StartWith("Error:"));

    /// <summary>
    /// A shell page's menu and footer leave some text, but it is still rendered rather than reported as not found.
    /// </summary>
    [Test]
    public async Task AShellPageWithAMenuAndAFooter_IsRendered_NotReportedAsNotFound()
    {
        var renderer = new FakeRenderer("Eskort Streaky Bacon 200g\nESKORT R65.99\nAdd to trolley");

        string result = await Tools(_ => Html(ShellPage()), renderer).VerifyQuote(Url, "ESKORT R65.99");

        Assert.That(result, Does.StartWith("Found:"));
        Assert.That(renderer.Calls, Is.EqualTo(1));
    }

    /// <summary>A shell page with no renderer is an empty page.</summary>
    [Test]
    public async Task AShellPageWithNoRenderer_IsPageEmpty()
    {
        string result = await Tools(_ => Html(ShellPage())).VerifyQuote(Url, "ESKORT R65.99");

        Assert.That(result, Does.StartWith("Page empty:"));
    }

    /// <summary>
    /// A quote that is only a price would match any product at that price on the page, so it is refused before any
    /// request, and the model is told to give the product.
    /// </summary>
    [TestCase("R22.99")]
    [TestCase("\"R 22,99\"")]
    [TestCase("R119.98/kg")]
    [TestCase("R22.99 each")]
    [TestCase("Now R22.99")]
    [TestCase("only R22.99 per kg")]
    [TestCase("Was R29.99 Save R7.00")]
    public async Task APriceOnlyQuote_WithoutItsProduct_IsRefused_WithoutARequest(string quote)
    {
        int requests = 0;
        string result = await Tools(_ =>
        {
            requests++;
            return Html(ListHtml);
        }).VerifyQuote(ListUrl, quote);

        Assert.That(result, Does.StartWith("Error:").And.Contain("product"));
        Assert.That(requests, Is.Zero);
    }

    /// <summary>A price right after its product's name is found, whatever the name's case.</summary>
    [TestCase("PnP Large Eggs 6 Pack")]
    [TestCase("pnp full cream milk 2l")]
    public async Task APriceRightAfterItsProduct_IsFound(string product)
    {
        string result = await Tools(_ => Html(ListHtml)).VerifyQuote(ListUrl, "R22.99", product);

        Assert.That(result, Does.StartWith("Found:"), product);
    }

    /// <summary>
    /// Another product's price is not found with this product: R22.99 is on the page, for the eggs and the milk, but
    /// the butter is R54.99.
    /// </summary>
    [Test]
    public async Task AnotherProductsPrice_IsNotFoundWithTheProduct()
    {
        string result = await Tools(_ => Html(ListHtml)).VerifyQuote(ListUrl, "R22.99", "PnP Salted Butter 500g");

        Assert.That(result,
            Does.StartWith("Not found with the product:").And.Contain("PnP Salted Butter 500g").And
                .Contain("unconfirmed"));
    }

    /// <summary>A product the page doesn't show is not found with the product.</summary>
    [Test]
    public async Task AProductThePageDoesntShow_IsNotFoundWithTheProduct()
    {
        string result = await Tools(_ => Html(ListHtml)).VerifyQuote(ListUrl, "R22.99", "Free Range Eggs 18 Pack");

        Assert.That(result, Does.StartWith("Not found with the product:"));
    }

    /// <summary>
    /// A price split across tags still matches: <c>&lt;span&gt;R&lt;/span&gt;&lt;span&gt;35.99&lt;/span&gt;</c> is
    /// "r 35.99" once its tags are spaces, read as r35.99.
    /// </summary>
    [Test]
    public async Task APriceSplitAcrossTags_StillMatches()
    {
        string result = await Tools(_ => Html(ProductHtml)).VerifyQuote(Url, "R35.99", Beef);

        Assert.That(result, Does.StartWith("Found:"));
    }

    /// <summary>
    /// A special's old price or saving between the name and the price doesn't hide the product's price.
    /// </summary>
    [TestCase("PnP Large Eggs 6 Pack", "R22.99")]
    [TestCase("PnP Salted Butter 500g", "R54.99")]
    public async Task ASpecialsOldPriceOrSaving_DoesntHideTheProductsPrice(string product, string quote)
    {
        string result = await Tools(_ => Html(SpecialsHtml)).VerifyQuote(ListUrl, quote, product);

        Assert.That(result, Does.StartWith("Found:"), product);
    }

    /// <summary>The old price or the saving is not taken for the product's price.</summary>
    [TestCase("PnP Large Eggs 6 Pack", "R29.99")]
    [TestCase("PnP Salted Butter 500g", "R7.00")]
    public async Task TheOldPriceOrTheSaving_IsNotTheProductsPrice(string product, string quote)
    {
        string result = await Tools(_ => Html(SpecialsHtml)).VerifyQuote(ListUrl, quote, product);

        Assert.That(result, Does.StartWith("Not found with the product:"), quote);
    }

    /// <summary>
    /// A special still doesn't let the next product's price through: the butter's saving is skipped, its own price is
    /// not, so the milk's R22.99 is not the butter's.
    /// </summary>
    [Test]
    public async Task ASpecialStillDoesntLetTheNextProductsPriceThrough()
    {
        string result = await Tools(_ => Html(SpecialsHtml)).VerifyQuote(ListUrl, "R22.99", "PnP Salted Butter 500g");

        Assert.That(result, Does.StartWith("Not found with the product:"));
    }

    /// <summary>
    /// A badge right before a price keeps the price's word boundary, so the next product's price doesn't pass for this
    /// one's.
    /// </summary>
    [Test]
    public async Task ABadgeBeforeThePrice_DoesntLetTheNextProductsPriceThrough()
    {
        string result = await Tools(_ => Html(BadgeHtml)).VerifyQuote(ListUrl, "R22.99", "PnP Salted Butter 500g");

        Assert.That(result, Does.StartWith("Not found with the product:"));
    }

    /// <summary>A badge right before a price still lets the product's own price be found.</summary>
    [Test]
    public async Task ABadgeBeforeThePrice_StillFindsTheProductsOwnPrice()
    {
        string result = await Tools(_ => Html(BadgeHtml)).VerifyQuote(ListUrl, "R54.99", "PnP Salted Butter 500g");

        Assert.That(result, Does.StartWith("Found:"));
    }
}
