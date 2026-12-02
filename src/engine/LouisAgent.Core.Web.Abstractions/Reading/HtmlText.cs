using System.Net;
using System.Text.RegularExpressions;

namespace LouisAgent.Core.Web.Abstractions.Reading;

/// <summary>
/// HTML as readable text (S, CL15, from WebTools): what FetchUrl, the page renderer and the search providers show.
/// </summary>
/// <remarks>
/// Public only for <see cref="ToText"/>, which a pack reads a page's words with (F35.1); the rest stays core's.
/// </remarks>
public static partial class HtmlText
{
    /// <summary>
    /// Converts HTML to readable text: main content only, markdown-style headings, lists, links and code.
    /// </summary>
    public static (string? Title, string Text) ToText(string html, Uri baseUri)
    {
        // Pages (and files checked out on Windows) may use CRLF; keep the output to plain \n so code blocks stay clean.
        html = html.ReplaceLineEndings("\n");
        string? title = TitleTag().Match(html) is { Success: true } t ? CleanInline(t.Groups[1].Value) : null;

        string content = Comment().Replace(MainContent(html), "");
        content = NonContent().Replace(content, " ");

        // Code blocks keep their line breaks; park them so the whitespace cleanup below leaves them alone.
        var blocks = new List<string>();
        content = PreBlock().Replace(content, m =>
        {
            blocks.Add("\n```\n" + WebUtility.HtmlDecode(Tag().Replace(m.Groups[1].Value, "")).Trim('\n') + "\n```\n");
            return $"\u0001{blocks.Count - 1}\u0001";
        });

        content = Heading().Replace(content, m =>
            $"\n\n{new string('#', m.Groups[1].Value[0] - '0')} {CleanInline(m.Groups[2].Value)}\n\n");
        // Images before links: a product tile is often an image alone inside its link, which kept nothing before.
        content = Image().Replace(content, m => ImageMarkdown(m.Value, baseUri));
        content = Anchor().Replace(content, m =>
        {
            string text = CleanInline(m.Groups["text"].Value);
            string href = WebUtility.HtmlDecode(m.Groups["href"].Value);
            if (text.Length == 0) return "";
            if (href.StartsWith('#') || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
                !Uri.TryCreate(baseUri, href, out var target) || target.Scheme is not ("http" or "https"))
                return text;
            return $"[{text}]({target})";
        });
        content = ListItem().Replace(content, "\n- ");
        content = BlockBreak().Replace(content, "\n");
        content = InlineCode().Replace(content, m => $"`{m.Groups[1].Value}`");
        content = WebUtility.HtmlDecode(Tag().Replace(content, ""));

        var lines = content.Split('\n').Select(l => Whitespace().Replace(l, " ").Trim());
        string text = BlankLines().Replace(string.Join('\n', lines), "\n\n").Trim();
        text = Placeholder().Replace(text, m => blocks[int.Parse(m.Groups[1].Value)]);
        text = BlankLines().Replace(text, "\n\n").Trim();
        // The page's own photo (FX24): from its main JSON-LD entity's image or og:image, first, unless the text
        // already shows that very file.
        if (LeadImage.Of(html, baseUri, title) is { } lead && !text.Contains(UrlOf(lead), StringComparison.Ordinal))
            text = text.Length == 0 ? lead : lead + "\n\n" + text;
        return (title, text);
    }

    /// <summary>
    /// The part of the page that's its own: what it marks as main, or its one article. Several articles and no main are
    /// cards, such as related posts, and the page's own words are outside them, so that's the whole body.
    /// </summary>
    /// <remarks>Guard clauses, one per case (ADR 0051).</remarks>
    private static string MainContent(string html)
    {
        bool cards = TagCount(html, "<main") == 0 && TagCount(html, "<article") > 1;
        if (!cards && MainOrArticle().Match(html) is { Success: true } main) return main.Groups["body"].Value;

        return BodyTag().Match(html) is { Success: true } body ? body.Groups[1].Value : html;
    }

    /// <summary>
    /// How many times a tag opens, by plain search (ADR 0057): "&lt;article" counts in "&lt;article class=card&gt;" and
    /// "&lt;ARTICLE&gt;", never in "&lt;articles&gt;".
    /// </summary>
    private static int TagCount(string html, string open)
    {
        int count = 0;
        for (int at = html.IndexOf(open, StringComparison.OrdinalIgnoreCase); at >= 0;
             at = html.IndexOf(open, at + open.Length, StringComparison.OrdinalIgnoreCase))
        {
            int after = at + open.Length;
            if (after == html.Length || !char.IsLetterOrDigit(html[after])) count++;
        }

        return count;
    }

    private static string UrlOf(string imageMarkdown) =>
        imageMarkdown[(imageMarkdown.LastIndexOf("](", StringComparison.Ordinal) + 2)..^1];

    /// <summary>
    /// An image as <c>![alt](url)</c> (a product's photo on a shop's page), or nothing: only one with alt text and an
    /// http(s) file that isn't an SVG, so icons, spacers and logos stay out. A lazy-loaded image's file is in
    /// <c>data-src</c> or the first entry of <c>srcset</c>, while <c>src</c> holds a placeholder; those win.
    /// </summary>
    private static string ImageMarkdown(string tag, Uri baseUri)
    {
        // A page can write an attribute twice; the first one counts, as in a browser.
        var attributes = Attribute().Matches(tag).DistinctBy(a => a.Groups["name"].Value.ToLowerInvariant())
            .ToDictionary(a => a.Groups["name"].Value.ToLowerInvariant(),
                a => WebUtility.HtmlDecode(a.Groups["value"].Value), StringComparer.Ordinal);
        string alt = CleanInline(attributes.GetValueOrDefault("alt")).Replace('[', '(').Replace(']', ')');
        if (alt.Length == 0) return "";
        // A lazy-loading plugin keeps the real file in one of these while src holds a placeholder (FX24: WordPress
        // sites use all four).
        string? file = new[] { "data-src", "data-lazy-src", "data-orig-file", "data-original" }
            .Select(name => attributes.GetValueOrDefault(name))
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        if (string.IsNullOrWhiteSpace(file) && attributes.GetValueOrDefault("srcset") is { } set)
            file = set.Split(',')[0].Trim().Split(' ', 2)[0];
        if (string.IsNullOrWhiteSpace(file)) file = attributes.GetValueOrDefault("src");
        if (string.IsNullOrWhiteSpace(file) || !Uri.TryCreate(baseUri, file.Trim(), out var target)
                                            || target.Scheme is not ("http" or "https") ||
                                            target.AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            return "";
        return $"![{alt}]({target})";
    }

    /// <summary>An inline fragment (a title, a snippet) as one line, tags gone and entities decoded.</summary>
    public static string CleanInline(string? html) =>
        Whitespace().Replace(WebUtility.HtmlDecode(Tag().Replace(html ?? "", "")), " ").Trim();

    /// <summary>
    /// The whole body with every tag a space and only what a browser never shows gone (VerifyQuote, F30): a price per
    /// kilo can sit outside <c>main</c>, in a footer or a sidebar. Stripped with nothing between, a badge joins its
    /// price ("newr54.99"), which then isn't seen as a price (FX16, the PR #54 re-review).
    /// </summary>
    public static string TagsAsSpaces(string html) => Tag().Replace(ScriptOrStyle().Replace(html, " "), " ");

    [GeneratedRegex(@"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleTag();

    [GeneratedRegex(@"<(main|article)\b[^>]*>(?<body>.*)</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex MainOrArticle();

    [GeneratedRegex(@"<body[^>]*>(.*)</body>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex BodyTag();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"<(script|style|noscript|svg|nav|footer|aside|form|iframe|template|button)\b[^>]*>.*?</\1>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex NonContent();

    [GeneratedRegex(@"<(script|style|noscript|template)\b[^>]*>.*?</\1>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptOrStyle();

    [GeneratedRegex(@"<pre[^>]*>(.*?)</pre>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex PreBlock();

    [GeneratedRegex(@"<h([1-6])[^>]*>(.*?)</h\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Heading();

    [GeneratedRegex(@"<a\b[^>]*href=""(?<href>[^""]*)""[^>]*>(?<text>.*?)</a>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Anchor();

    // An AMP page draws its images as <amp-img> (FX24): an image like any other.
    [GeneratedRegex(@"<(?:amp-)?img\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Image();

    [GeneratedRegex(@"(?<name>[\w-]+)\s*=\s*(?:""(?<value>[^""]*)""|'(?<value>[^']*)')")]
    private static partial Regex Attribute();

    [GeneratedRegex(@"<li\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ListItem();

    // No </li>: each <li> already starts a new "- " line.
    [GeneratedRegex(@"<(br|/p|p|/div|div|/tr|tr|/ul|/ol|/table|/section|section|/blockquote|blockquote|hr)\b[^>]*>",
        RegexOptions.IgnoreCase)]
    private static partial Regex BlockBreak();

    [GeneratedRegex(@"<code[^>]*>(.*?)</code>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex InlineCode();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"[ \t\r\f\v ]+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankLines();

    [GeneratedRegex("\u0001(\\d+)\u0001")]
    private static partial Regex Placeholder();
}
