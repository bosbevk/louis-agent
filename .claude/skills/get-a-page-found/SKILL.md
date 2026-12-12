---
name: get-a-page-found
description: Investigates how a site is found in search using Google's own guidance. Use for an SEO audit, low or falling search traffic, a site move, an indexing problem, a Search Console export, or a page aimed at a search. Holds how to check crawl access, indexing, redirects, search visibility, and whether the page answers the search. Page copy belongs to write-the-copy, layout to design-a-page, and adverts to plan-the-marketing.
---

# Get a page found

Google discovers URLs through links and sitemaps, crawls them, and decides which pages to index. Its ranking
systems decide what to show for each query. An indexed page can have zero impressions. Six stops come first.

1. **Never promise a place or a date.** Nobody can. Google: "Some changes might take effect in a few hours,
   others could take several months." Say what was changed and when it can be measured.
2. **Google's own page, read that day, is the source.** Never memory, and never an SEO blog's list of ranking
   factors. The rules move: the FAQ rich result left Google Search on 7 May 2026, and our open rows still planned one.
3. **A page is written for the person who searches, never for the search engine.** No word repeated to rank, no
   list of keywords, no page made in bulk with one name swapped. Google calls these keyword stuffing, doorway
   abuse and scaled content abuse, and they are spam (*What Google counts as spam*).
4. **A check changes nothing in the repo.** It reads, measures and reports. A fix is a step of its own on
   Louis's word: words through `/write-the-copy`, a page through `/design-a-page`, a fault through `/fix-a-bug`.
5. **Read the HTML the site serves, not the page a browser has built.** A crawler that runs no script reads
   only what the server sends (ADR 0109). So the check is `curl`, not the browser's inspector.
6. **Say what you could not see.** Search Console is Louis's, a cloud container can't reach the live sites, a
   web search from here shows American results, and no tool we have says how many people make a search. Each is
   said, never guessed.

## The steps

1. **Name the job and site.** Check one page against a search, audit a whole site or a move, read a Search Console
   report, or plan a page for a search. For low or falling traffic, follow *When search traffic is low or has fallen*.
2. **Read what we have.** The guide [Get a site found by search](../../../src/docs/guides/get-a-site-found.md)
   says what the framework does, what a site does and what the owner does. Then the site's own tests (*What
   holds it in the repo*), and F132's task record in GitHub Issues.
3. **Read Google's pages on the web, that day** (*Google's pages*), the ones the job rests on, and name each
   with the date it says it was last updated. A cloud container's shell may be refused, so use the web reader.
   A long page comes back cut: ask again for the one section you need, and say what was read as a summary.
4. **Name the search in the searcher's words.** They come from `/research-the-market` (how the reader names
   the thing), from Search Console's *Performance* report where Louis has one, and from the search itself: look
   at who answers it today and what kind of page they are. Adverts and big brands on a short search mean the
   longer and the local search comes first, as F132 says.
5. **Hold the page against the search** (*What a page needs*): is there one page of ours whose title, main
   heading and first lines say what was searched, and that holds something no other page does?
6. **Check the served page** (*The checks on a served page*), locally, and on the live site only where it can
   be reached.
7. **Rank what was found**: first what stops a page being read or indexed at all, then what makes two
   addresses hold the same words, then a page that answers no search, then the words. A slip with one right
   answer is told as a fix. A choice goes to Louis on its own, through `/put-a-finding`.
8. **Hand it over** (*Handing it over*).

## Google's pages

| For | Read |
|---|---|
| The whole craft, and what not to spend time on | [SEO starter guide](https://developers.google.com/search/docs/fundamentals/seo-starter-guide) |
| Discovery, crawling, indexing and ranking | [How Search works](https://developers.google.com/search/docs/fundamentals/how-search-works) and [ranking systems](https://developers.google.com/search/docs/ranking/ranking-systems-guide) |
| Traffic loss and old URLs | [Traffic drops](https://developers.google.com/search/docs/monitor-debug/debugging-search-traffic-drops) and [site moves](https://developers.google.com/search/docs/crawling-indexing/site-move-with-url-changes) |
| What the export measures | [Search Console Performance report](https://support.google.com/webmasters/answer/7576553) and [why chart and table totals can differ](https://support.google.com/webmasters/answer/17010575) |
| What a page must do to be in Search at all | [Search Essentials](https://developers.google.com/search/docs/essentials) and its [technical requirements](https://developers.google.com/search/docs/essentials/technical) |
| A page's title | [Title links](https://developers.google.com/search/docs/appearance/title-link) |
| A page's description | [Snippets](https://developers.google.com/search/docs/appearance/snippet) |
| Whether the words are worth finding | [Helpful, reliable, people-first content](https://developers.google.com/search/docs/fundamentals/creating-helpful-content) |
| What is spam | [Spam policies](https://developers.google.com/search/docs/essentials/spam-policies) |
| Which structured data Google still shows | [The gallery](https://developers.google.com/search/docs/appearance/structured-data/search-gallery), and [what changed](https://developers.google.com/search/updates) |
| AI Overviews and AI Mode | [Generative AI features](https://developers.google.com/search/docs/fundamentals/ai-optimization-guide) |

## What a page needs

What Google's pages said on 2026-12-01. Read the page again before a rule is used: this table says where to
look, and it will age.

| Part | The rule | Source |
|---|---|---|
| To be in Search at all | Googlebot isn't blocked, the page answers 200, and it has content that can be indexed | Technical requirements |
| The words | The words people search for are "in prominent locations on the page", such as the title and the main heading | Search Essentials |
| The title | Every page has one, its own, descriptive and concise. Never "Home", never the same words twice, and the site's name at the start or the end. There is no limit on its length, and Google cuts it to fit | Title links |
| The description | A short summary of this page only, that "informs and interests". Google gives no length and says so. It mostly builds the snippet from the page's own words, and uses the description when it describes the page better | Snippets |
| One address a page | "each piece of content on your site is only accessible through one individual URL" | Starter guide |
| The address | Words a reader can use in it. They hardly count for ranking | Starter guide |
| Links | A link's text says what the linked page is. Google finds pages mainly through links from pages it knows | Starter guide |
| Pictures | Alt text that says how the picture belongs to the words round it | Starter guide |
| The content | Something of its own: "original information, reporting, research, or analysis", for a reader and not "primarily made to attract visits from search engines" | People-first content |

**Our own rule is tighter in one place.** `PageDescriptionsTests` holds a description to 50 to 170 characters.
That is ours, so a description says something and is likely to show whole. Never call it Google's.

**What Google says not to spend time on** (the starter guide): the keywords meta tag, which Search doesn't use,
a word count, the order of headings, keywords in the domain, and E-E-A-T as a ranking factor ("No, it's not").

**For AI answers, nothing special.** Google says ordinary SEO is the base for AI Overviews and AI Mode, and
that no new file, markup or Markdown is needed: an `llms.txt` will "neither harm nor help". Structured data
isn't required for them either. So an ask to "optimise for AI search" is answered with this skill's checks.

## What Google counts as spam

- **Keyword stuffing**: "filling a web page with keywords or numbers" to rank.
- **Doorway abuse**: "sites or pages are created to rank for specific, similar search queries". A page per
  town or per trade with the same words and one name swapped is this.
- **Scaled content abuse**: many pages made mainly to rank, by a person or a model alike. One page per real
  search, each with words of its own, is not.
- **Link spam**: "creating links to or from a site primarily for the purpose of manipulating search rankings".
  Never a paid link, and never the same link posted everywhere.

## What holds it in the repo

| What | Where |
|---|---|
| Each page's title, as the host serves it | `PageTitlesTests` |
| One description a page, none repeated, 50 to 170 characters | `PageDescriptionsTests` |
| One main heading a page | `PageHeadingsTests` |
| Who runs the site, as structured data on the landing | `SiteFactsTests`, `Content/SiteFacts.cs` |
| The sitemap lists the pages only, and `robots.txt` names it | `SitemapTests`, one per site |
| The served head, its canonical link and its breadcrumb | `PageShellTests`, `SitePagesTests` |
| The structured data a page can say | The `Schema*` records in `src/web/LouisAgent.Web/Controls/Site/Meta/Schema` |

The first five are in `src/tests/site/LouisAgent.Site.Tests/Pages/Meta`, and the framework's own site has its
own in `LouisAgent.SiteFramework.Tests/Meta`. A title or a description changes test first (`/write-the-copy`).

## The checks on a served page

Start the site as `/check-a-page` says (*Run it locally*, and its made-up keys), then read what it serves:

```bash
# The head a crawler reads: the title, the description, the canonical link and the structured data.
curl -s http://127.0.0.1:5083/demos | grep -o -E '<title>[^<]*</title>|<meta name="(description|robots)"[^>]*>|<link rel="canonical"[^>]*>|<script type="application/ld\+json">'
# The page's words are in the HTML itself, with no script run.
curl -s http://127.0.0.1:5083/demos | grep -c '<h1'
# What a crawler may fetch, and the list of pages.
curl -s http://127.0.0.1:5083/robots.txt; curl -s http://127.0.0.1:5083/sitemap.xml | grep -c '<loc>'
```

- **The canonical link names the page**, on the site's one address. A section's address (ADR 0107) answers its
  whole page, so its canonical names the page and not itself (ADR 0128). A local run leaves
  `Api:SiteAddress:Address` blank (only `appsettings.Production.json` sets it), so the link carries the local host
  there: check its path.
- **No `noindex`**, in the head or in an `X-Robots-Tag` header (`curl -sI`), on a page meant for search.
- **The sitemap holds every page meant for search, once**, and no section.
- **On the live site**, the same three commands with its address, and one with `www.` in front, which must
  answer a 301 to the site's address. Where the container is refused, that look is named as Louis's.
- **Structured data** is checked by Louis in Google's Rich Results Test, which the guide names. Plan a kind of
  data only when the gallery lists it that day.

## Reading a Search Console report

Louis brings it, as a paste or a picture. The guide's part *What helps after that* says which rows are normal
for a young site and which one is a fault. Ask for the addresses under the row before looking for a cause, and
prove the cause on the served page before any fix is said. The *Performance* report answers what no thread can:
which searches showed the site, at what place, and how often they were clicked.

## When search traffic is low or has fallen

Read the chart dates, property and search type. Compare site totals with the Pages and Queries tables. Check
what the property includes, including subdomains and address variants. Query rows can omit anonymised searches.
Use the page rows to identify URLs that earned traffic and leave the intent of unreported queries unknown.

Compare All known pages with the submitted sitemap. Check excluded URLs in the sitemap first. Use examples
from the broader report to find broken old links or bad redirects. For a traffic drop, compare equal periods
where data exists and look for a route or host move before assigning a cause.

Compare top historical URLs with today's routes. Map each moved page to the closest equivalent using its old
content. Check the old response and its Location, the final response and canonical, and the destination's
indexing status where available. Use a direct permanent redirect for a confirmed move. A retired page with
no relevant successor may return 404 or 410. Keep current internal links and sitemaps on the final addresses.

For indexed pages with few impressions, compare the page with results for the intended search and identify
what original evidence it offers. Record impressions and clicks for that page before the change and compare
the same filters afterward. Google Web Search data measures Google. Use separate reports for Bing and AI referrals.

## Handing it over

Show Louis the search, the page that answers it or the gap, each finding with the line of served HTML or the
row that proves it, Google's page it rests on, and what was not seen. Then say what is his: the steps in the
guide's part *What the owner does, once*, a request for indexing after a change, and a look at *Performance*
after a few weeks, since Google says to wait that long before judging a change. Links people give can help
Google discover the page and are one signal its ranking systems use.

## An example

FX216. Search Console left 160 of louis-agent.dev's 197 pages out, 95 of them as "Duplicate, Google chose
different canonical than user". The served HTML proved the cause: a section's address answered its whole page
with a canonical link naming itself, the sitemap listed every section, and `www.louis-agent.dev` served a second
copy. Louis picked the fix from three options. The canonical now names the page, both sitemaps list pages only,
and with `Api:SiteAddress:Address` set any other host answers a 301. His part came after: the sitemaps sent in again, indexing
asked for on the landing and `/demos`, and *Validate fix* on the duplicates row.

## References

- [Get a site found by search](../../../src/docs/guides/get-a-site-found.md), the how-to this skill works from
- Google Search Central, the pages in *Google's pages*, read 2026-12-01
- [ADR 0109](../../../src/docs/adr/0109-a-page-is-served-as-html.md), a page is served as HTML,
  [ADR 0110](../../../src/docs/adr/0110-a-page-says-what-it-is-in-one-head.md), one head a page,
  [ADR 0128](../../../src/docs/adr/0128-a-site-names-one-address-per-page.md), one address a page
- GitHub Issues and the private planning repository, including FX216's fix record
