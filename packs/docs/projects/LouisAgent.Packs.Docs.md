# LouisAgent.Packs.Docs

> **Explanation.** What the docs pack does and why it's built this way. **Elsewhere:** the rule behind it in
> [ADR 0080](../../../src/docs/adr/0080-a-tool-when-it-improves-the-prompt.md); building a pack in
> [Build a pack](../../../src/docs/guides/build-a-pack.md); who uses it, the guide in the site's corner, in the
> framework's site's [guide](../../../src/docs/projects/LouisAgent.Identities.Guide.md).
> **Kind:** library (`net11.0`) · **Path:** `packs/tools/LouisAgent.Packs.Docs/`

![The docs pack's three tools: ListDocs, SearchDocs and ReadDoc](diagrams/LouisAgent.Packs.Docs.svg)

A guide that answers about a project from memory invents; one that reads the project's docs first answers from what
was written and can say where. This pack gives a model three read-only tools over one folder of markdown: the index,
a search, a doc. It never writes and never leaves the folder. Louis's pick for the expert's knowledge (F109.3, B1):
a tool over the docs, not an index built at build time and not a digest in the prompt, because the docs are small
enough to read and an answer can then name its doc.

## The tools

| Tool | Does |
|---|---|
| `ListDocs(folder)` | The folders and the docs directly in one folder, folders first, as paths from the root; empty for the top, where `README.md` is the index |
| `ReadDoc(path)` | One doc whole, markdown or plain text, up to 1 MB, with LF line endings whatever the checkout wrote, so it reads the same on every machine |
| `SearchDocs(query, maxResults)` | Every line holding the text, case ignored, as `path:line: text`, up to 100, the docs walked in the order of the paths it shows, with `/`, so a search answers the same on every system; the walk is `WorkspaceWalk`'s, which never goes through a link, so a link inside the docs can't lead a search outside them, and each doc is read through the walk's `ReadLines`, which skips a doc that, or whose folder between it and the docs, became a link after the walk found it, asked as the doc is opened (a shorter window, not a closed one); it skips no folder by its name, so every doc `ListDocs` shows is searched |

A path that reaches outside the root, a file that isn't a doc (a picture, a film), a doc over 1 MB and a search
with no text are each refused with their reason, as `DocsToolMessage` says it. The same `WorkspaceBoundary` the
files pack uses keeps every path under the root.

## What its tools do to the world

They only read. `ListDocs`, `ReadDoc` and `SearchDocs` read the docs folder on this machine and write nothing, so each
`[ToolEffect]` says read-only, idempotent and closed-world.

## What the audit keeps readable

The audit record keeps each argument of a call as a keyed hash unless the tool marks it `[ReadableInAudit]`. This
pack marks the two that say which doc was read: the `folder` `ListDocs` listed and the `path` `ReadDoc` opened, both
relative to the docs root. `SearchDocs`' `query` is what was looked for, so it stays hashed, with its `maxResults`. In
a visitor's turn, as on the sites, every value is hashed, marked or not. What a pack may mark is in
[Build a pack](../../../src/docs/guides/build-a-pack.md#say-what-the-audit-may-keep-readable).

## The setting

`Packs:Docs:Root` (`Packs__Docs__Root` in an env file): the folder the docs are under. The builder reads it from the
host's `Packs:Docs` section when the pack is asked for by its type. Unset, the toolset reports it missing and stays off, so an instance
without docs runs as before. On the PC the demo's compose points it at the repo's docs; in the image it is the copy
the Dockerfile carries (`/app/docs`: `src/docs`, each demo's `docs/`, `packs/docs`, films left out).

![How it works: the pack is on when its folder is set, and its three tools read nothing outside it](diagrams/LouisAgent.Packs.Docs-flow.svg)

![A search, then a read: a search gives paths and lines, a read gives the doc whole, and a path outside the root is refused](diagrams/LouisAgent.Packs.Docs-sequence.svg)

![The types: the pack, its setting, its three tools and the boundary that keeps every path under the root](diagrams/LouisAgent.Packs.Docs-interface.svg)

## Tests

`packs/tests/LouisAgent.Packs.Docs.Tests`: the pack's name, guide and setting; the three tools over a small docs folder
made per test; every tool's shape as MCP needs it; the texts pinned to a golden.
`packs/tests/LouisAgent.Packs.Docs.IntegrationTests`: a search through a real link inside the docs to a folder outside
them, which finds nothing there; the link is a junction on Windows and a symbolic link elsewhere.

---
[Packs' docs](../README.md) · Related: [general packs](general-packs.md)
