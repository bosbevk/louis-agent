# LouisAgent.Core.Web.Abstractions — design

> **Explanation.** What the agent's web access and a pack that reads the web share, beyond the interfaces the pack
> contract names. **Elsewhere:** those interfaces in [LouisAgent.Abstractions](LouisAgent.Abstractions.md); the
> browser, search and rendering that implement them in [LouisAgent.Core.Web](LouisAgent.Core.Web.md); the web tools
> in [the general packs](../../../packs/docs/projects/general-packs.md).

> **Kind:** contracts library (`net11.0`) · **Path:** `src/engine/LouisAgent.Core.Web.Abstractions/` ·
> **References:** `LouisAgent.Abstractions` only · **Used by:** `LouisAgent.Core`, `LouisAgent.Core.Web`,
> `LouisAgent.Packs.Web`

![The web's shared parts: its texts, the providers a host names, reading a page, and what happens when the web isn't there](diagrams/LouisAgent.Core.Web.Abstractions.svg)

## Purpose

The agent reaches the web through two sides. The engine's web access, in `LouisAgent.Core.Web`, holds the browser,
the search providers and the renderers. The web pack, `LouisAgent.Packs.Web`, holds the tools the model calls,
such as `WebSearch` and `FetchUrl`. A pack may never reference the engine, yet both sides must say the same texts,
read a page the same way and throw the same exceptions. This project is what they share.

It references only [LouisAgent.Abstractions](LouisAgent.Abstractions.md), never the engine, so a pack may take it.
A pack that doesn't read the web never needs it: only the packs a test names may reference it, and today that is the
web pack alone.

The doc says first why these parts are apart from the contracts, then walks them in the order a web call meets
them: the provider a host picks, reading the page, the answer's text, and what happens when a part fails.

## How it works

### 1. Split by who names them

The web's four interfaces, `IWebBrowser`, `IWebSearchProvider`, `IPageRenderer` and `IPageFetcher`, are not here.
The pack contract's `IPackContext` names them, so they stay in `LouisAgent.Abstractions` with that contract, beside
the records they carry. An interface stays with the contract that names it. This is Fowler's Separated Interface:
the interfaces sit with the contract, and their implementations in `LouisAgent.Core.Web`.

What is here, no contract names. Only the web's own code does, on both sides of the line between the engine and
the packs. So the web contracts are split by who names them, and a pack that reads files or does sums takes the
contracts alone, without the web's texts and readers.

![The parts here: the stand-ins implement the interfaces the contracts keep, and the readers turn a page into text](diagrams/LouisAgent.Core.Web.Abstractions-interface.svg)

### 2. The providers a host may name

A host picks its search engine with `Agent:WebSearchProvider`, and its page renderer with `Agent:PageRenderer`.
Their names are the enums `WebSearchProviderKind` and `PageRendererKind`, read once and in the order the "supported"
message lists them ([ADR 0024](../adr/0024-choices-are-enums.md)). `ddg` is another name for DuckDuckGo. When no
renderer is named, Chrome is picked when its address is set, and Tavily otherwise.

### 3. Reading a page

`HtmlText` turns a page's HTML into readable text, which is what `FetchUrl`, the page renderer and the search
providers show the model. When that text doesn't already show the page's lead photo, it adds it, from `LeadImage`.
`LeadImage` looks where the page declares its photo for machines, not where the body shows it, because a page's
photo is often lazy-loaded or has no alt text, and the text keeps none of it. It hands the photo back as
`![title](url)`. To find it, it reads the page's JSON-LD blocks through `JsonLdBlocks`, which gives every block of
the page in page order and skips one that isn't valid JSON
([ADR 0067](../adr/0067-a-pages-own-data-before-its-text.md)).

### 4. What a tool answers with

Every text a web tool or a provider answers with is a member of `WebToolMessage`, such as `SearchQueryEmpty`, with
its words in its `[Description]` and a holes record for each member that has holes, in `Messages/Holes/`
([ADR 0009](../adr/0009-message-text-as-enum-templates.md)). The engine says them when a provider fails, and the web
pack when a call is wrong, so both sides say the same words.

### 5. When the web isn't there

Each part has its own exception: `WebSearchException`, `PageRenderException`, `WebBrowserException`, and
`BlockedAddressException` for an address the network guard refuses. When a part isn't set up at all, the engine
hands the pack a stand-in instead of nothing. `UnavailableSearchProvider`, `UnavailablePageRenderer` and
`UnavailablePageFetcher` implement the interfaces and, when called, fail with the reason it isn't set up. That is the
Null Object pattern: a tool asks the stand-in like any other part, and its answer tells the model why the web can't
help.

*Decided in:* CL33, F41.3.1, [ADR 0027](../adr/0027-engine-identities-and-packs.md),
[ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md).

## Structure

The place to look a file up. Paths are from `src/engine/LouisAgent.Core.Web.Abstractions/`.

| Path | What's in it |
|---|---|
| `Choices/` | `WebSearchProviderKind`, `PageRendererKind` |
| `Reading/` | `HtmlText`, `JsonLdBlocks`, `LeadImage` |
| `Messages/` | `WebToolMessage`, and its holes in `Holes/`, a folder for each kind of call |
| `Search/` | `WebSearchException`, `UnavailableSearchProvider` |
| `Rendering/` | `PageRenderException`, `UnavailablePageRenderer` |
| `Fetching/` | `BlockedAddressException`, `UnavailablePageFetcher` |
| `Browsing/` | `WebBrowserException` |

## Tests

It has no test project of its own: its parts are held where they are used. The readers are tested in
`src/tests/engine/LouisAgent.Core.Web.Tests/`: `HtmlTextTests` and its neighbours in `Fetching/`, and
`JsonLdBlocksTests` in `StructuredData/`. `MessageEnumTests` reads `WebToolMessage` with the engine's other message
enums, and holds each template's holes well formed.
`ProjectReferenceTests` holds that only the packs its `WebPacks` names reference this project, and
`ArchitectureTests` reads a namespace of this project as its own, never as a folder of `LouisAgent.Core`.

## Limits and plans

It is a package of its own ([ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md)), with no
release yet: [Publish the framework](../guides/publish-the-framework.md) says it is tagged before the next release of
`LouisAgent.Core`.

## Related docs

[LouisAgent.Abstractions](LouisAgent.Abstractions.md) · [LouisAgent.Core.Web](LouisAgent.Core.Web.md) ·
[LouisAgent.Core](LouisAgent.Core.md) · [The general packs](../../../packs/docs/projects/general-packs.md)

---
[Projects](README.md) · Related: [LouisAgent.Abstractions](LouisAgent.Abstractions.md) · [LouisAgent.Core.Web](LouisAgent.Core.Web.md)
