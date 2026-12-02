using LouisAgent.Core.Web.Abstractions.Reading;
using LouisAgent.Core.Web.Fetching;

namespace LouisAgent.Core.Web.Tests.Fetching;

/// <summary>
/// An AMP page draws its images as <c>&lt;amp-img&gt;</c> and may have no og:image or JSON-LD. Such an image counts as
/// an <c>&lt;img&gt;</c>: kept with its alt text, left out without it, as a related article's thumbnail is.
/// </summary>
public class HtmlTextAmpImageTests
{
    private const string AmpPage = """
                                   <html amp><head><title>Maklike Kerrie Hoender Resep</title></head><body>
                                   <article><h1>Maklike Kerrie Hoender Resep</h1>
                                   <amp-img width="1024" height="681" src="https://idata.hiloved.com/imgs/71c8af47bc3e39b6-1024x681.jpg" class="wp-post-image" layout="responsive" alt="Maklike Kerrie Hoender Resep"></amp-img>
                                   <p>500 g hoender</p>
                                   <amp-img src="https://idata.hiloved.com/imgs/80d8e84224cd33b5-120x86.jpg" width="120" height="86" layout="responsive" class="amp-related-image"></amp-img>
                                   </article></body></html>
                                   """;

    [Test]
    public void AnAmpImage_WithAltText_BecomesAMarkdownImage()
    {
        var (_, text) = HtmlText.ToText(AmpPage, new Uri("https://af.hiloved.com/maklike-kerrie-hoender-resep/"));

        Assert.That(text,
            Does.Contain(
                "![Maklike Kerrie Hoender Resep](https://idata.hiloved.com/imgs/71c8af47bc3e39b6-1024x681.jpg)"));
    }

    [Test]
    public void AnAmpImage_WithNoAlt_IsLeftOut_AsAnImgWithNoAltIs()
    {
        var (_, text) = HtmlText.ToText(AmpPage, new Uri("https://af.hiloved.com/maklike-kerrie-hoender-resep/"));

        Assert.That(text, Does.Not.Contain("80d8e84224cd33b5"));
    }
}
