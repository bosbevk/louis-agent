# The feature catalogue

> **Reference.** Every capability the framework has today, what it does and where it lives
> in the code. **Elsewhere:** how each project works inside in [projects/](../projects/README.md); why it is built
> this way in [adr/](../adr/README.md). GitHub Issues and the private planning repository hold project tracking and plans.

![The framework's features: the engine in the middle, what it runs on, the hosts that put it in front of people, and what proves and ships it](diagrams/catalogue.svg)

## What this catalogue is for

louis-agent is an AI bootstrap for .NET: a C# framework for building, hosting and running AI agents inside your own
applications. This catalogue lists what it can do today, so you can answer "does it do X?" in one place without
reading thirty design docs. Each row says what the feature does in plain words and where to open the code.

The framework rests on three ideas, and you'll see them on every page. The **engine** is how an agent thinks: it talks
to a model, runs the tools the model asks for, and keeps the conversation. An **identity** is who the agent is: its
voice, its roles and which other agents it may ask. A **pack** is what the agent can do: a set of typed C# tools,
with their instructions and settings. An application picks the identities and packs it needs, names its model, and
starts a host. The same agent then works from a terminal, from Rider, from a website, over HTTP or through an MCP
client, and nothing about the agent changes between them.

## How to read a row

Every area has its own page, and every page is a set of tables. A row names a capability, says what it does for you,
and points at the code.

A path in *Where it lives* is from the repository's root. A project's name, such as `LouisAgent.Core`, is the folder
of that name under `src/` (the folders are listed in [the repo map](../../../.claude/rules/repo-map.md)).

## The areas

The catalogue is split by area, so each page stays short enough to read in one sitting. Read them in this order if
you're new: the engine first, since everything else is built around it.

| Page | What it covers |
|---|---|
| [The engine](engine.md) | The agent loop, tools, tool search, skills, prompts, delegation to other agents, sequences, model providers, the web the engine reads, files and replay |
| [Usage, costs and budgets](usage-and-budgets.md) | How every model request is measured and priced, the ledger, the running totals, and the budgets that warn, ask or stop |
| [Safety](safety.md) | Approvals, the workspace boundary, running processes safely, the network guards, keys, chat ownership, the open door and signing in |
| [Hosts and the API](hosts-and-api.md) | The one builder every host composes through, the CLI, Rider's ACP host, the MCP server, every HTTP route, accounts and stored sessions |
| [Packs and identities](packs-and-identities.md) | The contracts an agent is built from, every pack and its tools, the data feeds, imports and screens |
| [Evals](evals.md) | Eval files, the facts checked in code, the judge, runs, replay and the admin pages |
| [The web](web.md) | The framework's Blazor web: the shared chat, controls, places, themes, the admin, the docs and framework pages, diagrams |
| [Infrastructure](infrastructure.md) | Where everything is stored, logs and traces, CI and releases, packages, Docker, Azure, the test helpers and the tools |
| [Examples](examples.md) | What the repo builds on the framework: the coding agent, the triage team, the guide, the showroom, the starter site |

## Keeping it true

This catalogue is only useful while it matches the code. So a feature, fix or cleanup that changes what the framework
can do changes its row here, in the same pull request. A new capability gets a row. A removed one loses its row.
A row says what is there, never how it came to be.

A test holds the part of this that code can check. `CatalogueTests`, in core's tests, reads the catalogue's pages
and fails when a pack, a tool, a package or a route of the API isn't named in them. A tool is named as the model
calls it, such as `Calculate`, a pack and a package by their project, and a route as its verb and whole address,
such as `GET /v1/sessions/{id}`. The routes come from the route tables the hosts' own tests pin to what runs: the
API's, the accounts' and the site's program's, so a route the catalogue leaves out fails by its exact address. A
person keeps each description true as the code changes.

---
[Docs index](../README.md) · Related: [projects/](../projects/README.md), [adr/](../adr/README.md)
