# LouisAgent.Core.Web — design

> **Kind:** library (`net11.0`) · **Path:** `src/engine/LouisAgent.Core.Web/` · **References:** LouisAgent.Core,
> LouisAgent.Core.Web.Abstractions (and through them LouisAgent.Abstractions and the choices), PuppeteerSharp ·
> **Used by:** every program that gives its agent the web: the coding demo's API, CLI, ACP and MCP programs, the Puls
> and starter APIs, and the two sites' APIs
> **Also shows:** `component`

![Web access, and its parts: the robots policy, the browser, search and rendering, and the recorders](diagrams/LouisAgent.Core.Web.svg)

## Purpose

This project is how the agent reads the web. It holds the real implementations of the web contracts, whose
interfaces are in `LouisAgent.Abstractions` and the rest in `LouisAgent.Core.Web.Abstractions`, and core's engine
takes them through its `IWebAccess` seam.

A host that wants its agent to read pages names it on the builder, `agent.Web()`, which hands core `WebAccess.Create` (`WebPart`). A host
that doesn't ships no browser at all. Its web tools then just say web access isn't set up, because core falls back
to `NoWebAccess`, its Null Object (a stand-in that answers "not here" instead of failing). Keeping it in a library of
its own means core ships no browser binary.

*Decided in:* CL33, [ADR 0091](../adr/0091-web-access-and-telemetry-are-libraries-on-core.md).

## How it works

Here's one fetch, from start to finish.

![One fetch: a recorded answer in a replay; live, robots.txt first, the SSRF guard, the fetch or visit, and the answer written down](diagrams/LouisAgent.Core.Web-flow.svg)

`WebAccess.Create(options, replay)` builds everything once per process. There are six parts, and each one builds on
the ones before it.

### 1. The robots.txt policy

Every site can say what it doesn't want read, in its `robots.txt` file. There's one policy for the whole process,
`Robots/RobotsPolicy`, and every fetcher and the browser obey it. It reads each site's file through a fetcher of its
own, one that has no policy, so it doesn't ask itself for permission.

*Decided in:* F35, [ADR 0068](../adr/0068-every-fetch-obeys-robots-txt.md).

### 2. The guarded browser

Some pages only show up once JavaScript has run, so there's one real browser: `ChromeWebBrowser`, a headless Chrome
at `Agent:BrowserUrl`, in `Browsing/`. It uses the user agent the settings say, so it's honest about what it is.

It's wrapped twice. Where a replay store is kept, the recorder goes round Chrome, and `RobotsWebBrowser` goes round
both. The robots guard is on the outside, so a page robots.txt closes never reaches the recording or Chrome. If
there's no usable address, there's no browser, and a toolset that needs one is then unavailable. This one browser is
shared by everything that reads a page, the page renderer and the shops among them, so they share one store too.

`RenderPolicy` decides what a visit is allowed to do. `LostContexts` names the errors Chrome's library loses by
design, so the crash handler is told to expect them.

`ChromeWebBrowser` keeps a visit's flow, and four parts in `Browsing/Chrome/` do one job each. `ChromeConnection`
reaches Chrome by address, since it answers its DevTools only by IP or as localhost, and reads where its WebSocket
is from Chrome's own version answer. `RequestGuard` puts every request the page makes to `RenderPolicy` and stops
WebSockets before the page's scripts run. `CapturedResponses` keeps the responses a caller asked for, each read by a
task of its own and all awaited before the visit ends. `PageSettle` gives a loaded page the host's settle wait,
ten seconds by default, to go quiet, or to answer when the visit captures.

Chrome is driven over its DevTools protocol by PuppeteerSharp, which only connects and never downloads a browser of
its own. A visit connects, opens a page, loads it within the host's load wait, lets it settle, keeps what it was asked to
capture, then closes the page and drops the connection. Only so many pages are open at once across the whole
process, the host's page cap, four by default, so lookup agents reading at the same time don't each open a tab. A
visit that brings a session, the cookies it starts with, or one of our scripts to run once the page has loaded, gets
a browser context of its own, dropped after, and hands back the cookies the site set; so one area's cookies never
reach another visit. A plain visit shares the browser's default context.

*Decided in:* F33, [ADR 0038](../adr/0038-the-browser-says-what-it-is.md).

### 3. Search

The search provider, in `Search/`, is whichever one `Agent:WebSearchProvider` names, picked by
`WebSearchProviderFactory`: Tavily, Google, SearXNG or DuckDuckGo (`ddg` works too). With none named, it takes Tavily
when its key is set, else Google when its key and engine ID are, else SearXNG when its address is, else DuckDuckGo.
Each comes with a setup that says "not set up" when its keys are missing.
Where a store is kept, it's wrapped by `RecordedSearchProvider`. And a host can bring its own provider instead,
through `Create(options, replay, search)`.

### 4. Rendering a page

The page renderer, in `Rendering/`, is the one `Agent:PageRenderer` picks through `PageRendererFactory`: Chrome,
through the one browser, or Tavily. With none named, it's Chrome when `Agent:BrowserUrl` is set, else Tavily when its key is. A new
renderer is made for each ask.

### 5. A fetcher per call

Each call gets its own fetcher, `Fetching/PageFetcher`, under the one robots policy and the replay store. It follows
up to five redirects, and on every hop it asks two things before it sends anything. First, the SSRF guard that core
keeps checks the address isn't private, loopback or link-local, so the agent can't be used to reach internal
services. Second, the robots policy checks the site's robots.txt. When the answer comes, the page's own no-AI signals
are checked too. A refusal throws just as the address guard does, so the tools report it the same way.

In a replay, nothing leaves the process, so the per-hop address check is skipped. The robots policy is still asked,
from the recording.

### 6. Recording and replaying

The recorders, in `Replay/`, are `RecordedFetchHandler`, `RecordedSearchProvider` and `RecordedWebBrowser`. They
write what the web answered into core's replay store, and in a replay they read it back instead. That way an eval's
run costs nothing to repeat. The replay clock stays in core, beside the store.

*Decided in:* F18.

### What a pack sees

None of this changes what a pack gets. Its `IPackContext` (that's `ToolsetContext`) answers `WebSearch`, `Browser`,
`Renderer` and `NewFetcher()`, all from the seam. A host can also ask the seam's `Setup` which search provider and
renderer the settings picked, and whether each is set up.

![Web access: from a host's program to IWebAccess and the parts behind it](diagrams/LouisAgent.Core.Web-diagrams.svg)

![Fetching a page: a pack's tool gets a fetcher through the seam, and the fetcher asks the robots policy before it reads](diagrams/LouisAgent.Core.Web-diagrams-2.svg)

These are the types involved:

![The types: WebAccess is core's web seam, holding a search, a renderer and a browser that factories pick, each behind its interface](diagrams/LouisAgent.Core.Web-interface.svg)

## Structure

```
src/engine/LouisAgent.Core.Web/
├── WebAccess.cs          # Create: the host's entry, core's IWebAccess made real
├── WebPart.cs            # Web() on the builder (F140.1)
├── Browsing/             # ChromeWebBrowser, RobotsWebBrowser, WebBrowserFactory, LostContexts, RedirectBodies; Policy/ (RenderPolicy, RenderVerdict); Chrome/ (ChromeConnection, ChromeVersion, RequestGuard, CapturedResponses, PageSettle)
├── Fetching/             # PageFetcher, RobotsFileFetch
├── Messages/             # WebLogMessage (ADR 0009)
├── Rendering/            # PageRendererFactory, PageRendererKind; Providers/ (Chrome, Tavily), Setups/ (one per renderer)
├── Replay/               # RecordedFetchHandler, RecordedSearchProvider, RecordedWebBrowser; Answers/ (ReplayPage, ReplayResponse)
├── Robots/               # RobotsPolicy, RobotsFile, RobotsVerdict; Rules/ (the robots.txt reader), Signals/ (a page's no-AI signals)
└── Search/               # WebSearchProviderFactory, WebSearchProviderKind; Providers/ (DuckDuckGo, Google, SearXNG, Tavily), Setups/
src/tests/engine/LouisAgent.Core.Web.Tests/   # the same folders, plus WebAccessTests; the robots fixtures under Robots/Fixtures/
```

The namespaces are `LouisAgent.Core.Web.*`: the folder path under the library's root namespace.

## Configuration

Its settings are in the `Agent` section. The browser takes `BrowserUrl` and `BrowserUserAgent`. Search takes
`WebSearchProvider`, plus each provider's keys (`TavilyApiKey`, `GoogleSearchApiKey` and `GoogleSearchEngineId`,
secrets) and SearXNG's `SearxngUrl`. The renderer takes `PageRenderer`, and the replay store, `WebReplay`, lives in
`ReplayDirectory`. How long a page may take and how large it may be are `Limits:Web`. Every one is in a program's
`appsettings.json` at its default ([Setup](../SETUP.md)).

## Tests

The tests are in `src/tests/engine/LouisAgent.Core.Web.Tests`, and they need no network. They cover the browser's
policy and lost contexts, the fetcher and the robots file fetch, and the robots rules and signals, on real files.
The rendering and search setups and providers run on the stub handler. The recorders run on the shared replay
fixtures in `LouisAgent.Testing/Replay`.

`WebAccessTests` checks the whole: the browser `Agent:BrowserUrl` names comes under the policy, there's no browser
without an address, and a host's own search provider is recorded only where a store is kept.

## Limits and plans

The hand-built shop readers and recipe sources stay in their packs, not here. A new search provider or renderer is a
member of its kind's enum, a provider class and a setup class here. The replay clock is core's, and the recorders are
here.

`RedirectBodies` is a workaround. PuppeteerSharp leaves every redirect's body as a failed task that nothing awaits,
so without it the runtime would report an unawaited failure once per redirect a page followed. It goes when a
PuppeteerSharp release awaits its own (CL35, open in the work log).

## Related docs

[LouisAgent.Core](LouisAgent.Core.md) · [LouisAgent.Core.Telemetry](LouisAgent.Core.Telemetry.md) ·
[ADR 0091](../adr/0091-web-access-and-telemetry-are-libraries-on-core.md) · [ADR 0068](../adr/0068-every-fetch-obeys-robots-txt.md) ·
[ADR 0038](../adr/0038-the-browser-says-what-it-is.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Plans](../plans/README.md)
