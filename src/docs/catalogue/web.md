# The web

> **Reference.** The framework's Blazor web: the chat every site shares, the controls a page is built from, places,
> public pages a search engine reads, themes, the admin, and the areas a site opts into. Each feature and where it
> lives. **Elsewhere:** how the web works inside in [LouisAgent.Web](../projects/LouisAgent.Web.md);
> the rules in [ADR 0084](../adr/0084-every-site-is-built-on-the-frameworks-web.md) and
> [ADR 0125](../adr/0125-a-site-is-configured-framework-components.md).

![The web: LouisAgent.Web holds the chat, the controls and the frames; a site opts into accounts, budgets, evals, places, docs, the framework's pages and a theme](diagrams/web.svg)

Every site built on the framework shares one web, `LouisAgent.Web`. It holds the chat and its frame, the admin's
frame, the frame of a site's public pages, and the controls those pages are made of. A site holds only what makes it
itself: its words, its brand and colours, its own pages, and which packs and areas it uses. A page holds no HTML of
its own. It is framework controls given its words and data, so a part any site could draw is built once, here.

The web is a Blazor WebAssembly app that the API serves, and the API draws a public page to HTML on the server for a
search engine. Layout is Bootstrap 5.3's, in the whole solution, and our Sass writes only what Bootstrap doesn't do
([ADR 0085](../adr/0085-styles-are-written-in-sass.md)). The frontend is frozen while the framework gets ready: it is
touched only when core work needs it or to fix a defect.

The page starts with what a visitor sees first, the chat, and then what a page is built of. The public pages and
the look follow, and last the areas a site opts into. A path is under `src/web/` unless it names another folder.

## The chat

| Feature | What it does | Where it lives |
| --- | --- | --- |
| The shared chat | A chat that opens a session, sends messages and draws the answer as it streams: its words, its thinking and each tool call | `LouisAgent.Web/Chats/`, `Api/` |
| Markdown made safe | One Markdig pipeline: raw HTML shown as text, links only `http(s)` and `mailto`, images only from known hosts or a tool's own image, so a model can't send the chat's data elsewhere | `LouisAgent.Web/Text/` |
| Approvals in the chat | A call waiting on the person is a card to approve, once or for this chat, or refuse. A call asked about every time has no button for this chat, after a reload too | `LouisAgent.Web/Controls/Turns/Approvals/ApprovalCard.razor`, `Chats/Approvals/` |
| A skill's draft | The draft the agent made, shown whole, with its approve and reject bound to its hash | `LouisAgent.Web/Controls/Turns/Approvals/SkillCard.razor` |
| Answers with more than words | The Site pack's `ShowCard` and `Offer` are drawn as a card and as buttons, a choice sent as the visitor's message; the answer an `Offer` or an `AskFor` carries is drawn as the answer's words | `LouisAgent.Web/Chats/` |
| A subagent's work | What an asked agent did, folded under the call; or shown in a window on the page, where the visitor carries on with that agent | `LouisAgent.Web/Chats/`, `Components/` |
| Cost on every turn | A turn's tokens and cost, in the currency the browser picked, from the API's rates | `LouisAgent.Web/Usage/`, `Components/CurrencySwitcher.razor` |
| Kept in the browser | Chats and their secrets stay in the browser's `localStorage`; nothing about a visitor's chat list is kept on the server | `LouisAgent.Web/Storage/` |
| The chat in a corner | `<ChatWidget Identity="…" />` drops the chat into any page, folded in a corner, sending the page the visitor reads | `LouisAgent.Web/Controls/Widget/` |
| Words a site can replace | The chat's words come from one set, English by default, which a site can replace | `LouisAgent.Web/Chats/Words/ChatWords.cs` |
| Pacing | The answer's text is evened out so it reads smoothly as it streams | `LouisAgent.Web/Api/` |

## What a page is built of

| Feature | What it does | Where it lives |
| --- | --- | --- |
| Controls | More than fifty folders of controls: bands, cards, tiles, a hero, facts, prices, lists, tables, forms, questions, code listings, frames, figures, charts, trend bars, a ticker, a loader and more | `LouisAgent.Web/Controls/` |
| A page is controls | No page or view holds HTML; a raw element lives only inside a control the theme styles | `LouisAgent.Web/Controls/`, `RazorHasNoCodeTests` |
| Words from a dictionary | A page's words are `PartWords<TPart, TValue>`, keyed by an enum of its parts, a test holding that every key has its words ([ADR 0132](../adr/0132-words-come-from-a-dictionary-factory.md)) | `LouisAgent.Web/Words/` |
| Diagrams on a page | A page declares a diagram as data, and it is drawn by the diagrams engine the docs use | `LouisAgent.Web/Controls/Graphs/`, `Figures/`, `LouisAgent.Diagrams`, `LouisAgent.Diagrams.Engine` |
| Slides, a flowing page or docs | A site lays its pages out as one of three, and a page may pick another | `LouisAgent.Web/Controls/Site/Slides/PageLayout.cs` |
| The /now board | A page that shows the work going on, read from GitHub, with a loader while it comes | `LouisAgent.Web/Now/`, `src/site/LouisAgent.SiteNow` |

## Places and public pages

| Feature | What it does | Where it lives |
| --- | --- | --- |
| Every place has an address | A section, a card, a page of a paged list each have their own address, such as `/pricing/plans`, never a `#` ([ADR 0107](../adr/0107-every-section-has-an-address.md)) | `LouisAgent.Web.Places` |
| A search over the places | A button in the header, or Ctrl+K, searches the site's places through `/v1/site/places` | `LouisAgent.Web/Controls/Site/Search/SiteSearch.razor` |
| The guide goes to a place | The guide knows the page the visitor reads and can show a place on it | `LouisAgent.Web.Places`, the Site pack's `ShowPage` |
| Pages a search engine reads | The API draws a page meant for search to HTML on the server, with its title, description, structured data, canonical link and share card | `src/hosts/LouisAgent.Api/Site/Rendering/PagePrerenderer.cs`, `Site/PageShell.cs`, `LouisAgent.Web/Controls/Site/Meta/PageHead.razor.cs` |
| A share card per page | A page wears its own `social-cards/{page}.png` when it has one | `src/hosts/LouisAgent.Api/Site/Cards/` |
| A sitemap | Every page listed in `sitemap.xml` | the site's own project |
| Every part ready for an agent | Tiles, cards and notes are pieces an agent can name and point to | `LouisAgent.Web/Controls/` |

## The look

| Feature | What it does | Where it lives |
| --- | --- | --- |
| A theme is values | A theme sets every name the framework lists, for light and dark, and holds no rule for a component; a component reads names and never names a theme ([ADR 0124](../adr/0124-a-sites-look-is-a-theme-and-a-style.md)) | `LouisAgent.Web/Styles/`, `LouisAgent.Web.Themes` |
| Three themes | Glass and flat, each light and dark, and After hours, its dark style night and its light style dusk | `LouisAgent.Web.Themes/Glass/`, `Flat/`, `AfterHours/` |
| The themes as a package | A site outside this repository takes `LouisAgent.Web.Themes`, forwards the sheets it wants and gets their drawings | `LouisAgent.Web.Themes` |
| The visitor picks | The visitor picks a theme and light or dark, and the browser remembers | `LouisAgent.Web/Controls/Site/Looks/`, `Components/Areas/Themes/` |
| Styles beside their component | A component's styles sit in its `.razor.scss`, scoped and bundled; the globals are Sass | `LouisAgent.Web/Styles/` |

## Websites and apps

| Feature | What it does | Where it lives |
| --- | --- | --- |
| Fit for an app's web view | The shared web runs as a website and in the part of an app that shows web pages: each view keeps its own chats and keys, and nothing shared needs a browser-only package. The app itself isn't built | `LouisAgent.Web/Components/Areas/`, `SiteServices` in `src/tests/web/LouisAgent.Web.Testing` |
| Layout files carried | Bootstrap 5.3.3, highlight.js 11.11.2 and the fonts Geist, Geist Mono and Google Sans come from the framework's own address, each beside its licence. Only the code-review app still asks Google, for its two terminal fonts | `LouisAgent.Web/wwwroot/lib/`, `wwwroot/fonts/` |

## The areas a site opts into

A site names its areas with `AddSiteAreas`, and nothing is wired by hand from the framework
([ADR 0120](../adr/0120-nothing-is-hand-wired-from-the-framework.md)).

| Area | What it adds | Where it lives |
| --- | --- | --- |
| The admin | The admin's frame, the overview, a pack's screens and imports, and the prompt catalogue, behind the admin key, or with accounts on behind the operator's sign-in, with the way to it in the chat's sidebar and menu for the operator alone | `LouisAgent.Web/Layout/AdminFrame.razor`, `Pages/` |
| Accounts | Register, sign in, confirm, reset, profile, external sign-in, passkeys, two-factor and recovery codes; for somebody with several homes or companies, a page to pick one and a way to switch from the chat's sidebar, its menu or the profile; a page for somebody with none | `LouisAgent.Web.Accounts` |
| Budgets | The budget page and the visitors' asks | `LouisAgent.Web.Budgets` |
| Evals | The evals, a run and a conversation | `LouisAgent.Web.Evals` |
| Public evals | A run a site publishes, read and checked, and its public addresses | `LouisAgent.Web.Evals.Public` |
| Docs | A doc linked by its path, opened beside the page, and the pages' reading order | `LouisAgent.Web.Docs` |
| The framework's pages | Overview, getting started, how it works, features, cost and evals, examples and comparison, each a page a site opts into | `LouisAgent.Web.Framework` |
| A pack's own views | The Git pack's changes and branches, and the Files pack's workspace | `packs/web/` |

---
[Docs index](../README.md) · Related: [the catalogue](README.md), [LouisAgent.Web](../projects/LouisAgent.Web.md),
[Examples](examples.md), [Hosts and the API](hosts-and-api.md)
