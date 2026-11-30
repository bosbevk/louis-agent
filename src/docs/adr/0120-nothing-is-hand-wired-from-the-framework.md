# 0120. Nothing is wired by hand from the framework into an implementation

**Status:** Accepted · **Date:** 2026-11-12 (Louis, F127.6 step 9: "new ADR nothing is to be handwired from the
framework to implementation") · **Recorded:** 2026-11-12 · Amended 2026-11-13 (F144: the admin is a frame its areas
plug into; F142: an address under `/admin` is no public page) · Amended 2026-11-29 (an agent is added to a host with
its own Add method, built with F140) ·
Amends [0084](0084-every-site-is-built-on-the-frameworks-web.md) and
[0111](0111-the-frameworks-website-lives-in-src-site.md)

## Context

Before F127.6, every site's `Program.cs` built the framework's parts itself: `new SiteFrames(…)`, `new PackViews()`
filled by hand, `new ChatHandoff("chat")`, `AddLouisAgentEvals()`, `AddLouisAgentAccounts()`, the chat's five services,
and a router listing `FrameworkPages.With(AccountLibrary.Assembly, EvalLibrary.Assembly)`. The code-review app and the
starter repeated it near line for line, so a new site copied the list and could forget a part: neither linked the eval
pages it registered, and only Puls drew their sidebar links, by hand. A part the framework added later reached no site
until each was edited.

## Decision

- **An implementation takes the framework's parts only through the framework's builders**, never by building or
  registering a part itself. A site names its areas, `builder.Services.AddSiteAreas(areas => …)`: `Chat()`,
  `Admin(layout, views => …)`, `Showroom(demos)`, and a library's own area as an extension (`Evals()`, `Accounts()`).
  The builder registers each area's services, pages, frames and admin links, and the chat's plumbing for every site.
- **The admin is a frame its areas plug into** (amended 2026-11-13, F144, Louis: "admin must be the main admin layout
  for admin areas to plugin into, overview is an overview area, evals is the eval area inside admin layout"):
  `Admin(layout)` names the frame and its home at `/admin`, and nothing else. Every part inside it is an area with its
  pages, its sidebar links and its card on the home: `Overview(counts)`, `Packs(views)`, `Evals()`. An admin area
  named without the frame is refused at start-up.
- **An address under `/admin` is no public page of a site** (amended 2026-11-13, F142, Louis's pick of three, when
  louis-agent.dev kept the first admin page in a site's own project): the host's page list (`SiteRoutes`) leaves
  it out, so it is never rendered for a search engine and never in the list the guide searches. Over the areas
  telling the host which pages are theirs (more wiring for the same result) and the page in a project of its own
  (a project for one page).
- **What an implementation passes in is its own**: its layouts as types, its packs' views in the admin's lambda, its
  words and addresses. It never names a framework part (`SiteFrames`, `PackViews`, `ChatHandoff`, a library's
  `AddLouisAgent…`) and never lists the framework's page assemblies: its router reads `SiteAreas.PageAssemblies`.
- **One Composition Root per implementation** (Seemann): a static `Name` method (`CodeReviewAreas`, `PulsAreas`,
  `WebsiteAreas` in the starter, so a spawned site carries no "Starter", `LouisAgentDevAreas`) that its program and its tests both hand the builder, so the tests draw what
  the program draws.
- **An agent is added to a host with its own Add method** (added 2026-11-29, Louis: "we have to make it easy for
  devs to work with, to add an agent and to configure a host", "we have to make everything in this builder
  pattern"): a host names an agent once on the builder, `agent.AddPuls()`, and that method, which ships in the
  agent's own package, adds the identity and the packs it needs. A host never lists an agent's packs itself, and an agent never sets a
  pack: a pack's settings are the host's, so two agents that ask for one pack mean the same pack. Over
  a contract a package's one class implements, and over a host that finds installed agents by scanning. This binds
  the framework and every host built on it, from the day F140's builder and this child are built; until then a
  host still writes its catalogue by hand ([the draft](https://github.com/bosbevk/louis-agent/blob/c44925627/src/docs/plans/F140-an-agent-is-one-add-method.md)).
- **A new part is a new area or a new builder method**, added to the framework once, and every site that names the area
  gets it.
- **louis-agent.dev is an implementation too.** It lives in `src/site/` (ADR 0111), beside the framework, but it is a
  site built on the framework like any demo's, and keeps this rule as they do.
- **The rule covers the framework's parts, not the site's own**: a site still registers its own services as it likes
  (Puls's `GitState`, a site's own API client), beside the call that names its areas.
- **Held by a test**: `SitesNameTheirAreasTests` fails a site whose program doesn't call `AddSiteAreas`, or whose
  program or router wires one of the builder's parts by hand. A host program follows the same rule as it is touched.

## Consequences

- A site's program is a few lines: its HTTP client, its own words and addresses, and one call naming its areas.
- The framework changes its parts' wiring in one place, and every site follows; the eval studio's links now reach every
  admin that names the evals area, drawn by the framework once.
- A site that needs a part no area offers asks the framework for an area or a builder method, rather than wiring it
  itself.
- One order rule is left: a site's own words win only when registered before `AddSiteAreas`, since the builder adds its
  defaults where nothing is set. That is wiring by order, and a `Words(…)` builder method takes it away (TODO CL62).
- One call that registers a lot is harder to see into than a list, so each area's summary and the web's design doc say
  what it registers.

## Links

[0084](0084-every-site-is-built-on-the-frameworks-web.md) · [0111](0111-the-frameworks-website-lives-in-src-site.md) ·
[0010](0010-folders-by-concern.md) · Gang of Four, [Builder](https://refactoring.guru/design-patterns/builder) · Mark
Seemann, [Composition Root](https://blog.ploeh.dk/2011/07/28/CompositionRoot/)

---
[Docs index](../README.md) · [ADRs](README.md)
