# The feature catalogue

> **Reference.** Every feature the framework has today, what each one does, how far it is built, and where it lives
> in the code. **Elsewhere:** how each project works inside in [projects/](../projects/README.md); why it is built
> this way in [adr/](../adr/README.md); what comes next in [the work log](../work-log.md) and
> [the roadmap](../../../ROADMAP.md).

![The framework's features: the engine in the middle, what it runs on, the hosts that put it in front of people, and what proves and ships it](diagrams/catalogue.svg)

## What this catalogue is for

louis-agent is an AI bootstrap for .NET: a C# framework for building, hosting and running AI agents inside your own
applications. This catalogue lists everything it can do, so you can answer "does it do X?" in one place without
reading thirty design docs. Each row says what the feature does in plain words, whether it is built, and where to
open the code.

The framework rests on three ideas, and you'll see them on every page. The **engine** is how an agent thinks: it talks
to a model, runs the tools the model asks for, and keeps the conversation. An **identity** is who the agent is: its
voice, its roles and which other agents it may ask. A **pack** is what the agent can do: a set of typed C# tools,
with their instructions and settings. An application picks the identities and packs it needs, names its model, and
starts a host. The same agent then works from a terminal, from Rider, from a website, over HTTP or through an MCP
client, and nothing about the agent changes between them.

## How to read a row

Every area has its own page, and every page is a set of tables. A row names a feature, says what it does for you,
gives its status and points at the code. The status is one of three words, and each means something exact.

| Status | What it means |
|---|---|
| **Built** | It is in the code on `main`, it has tests, and you can use it today. |
| **Partial** | Part of it is built and part isn't. The row says which part is missing. |
| **Planned** | It isn't in the code. The row gives the id of its row in [the work log](../work-log.md), where its plan lives. |

A path in *Where it lives* is from the repository's root. A project's name, such as `LouisAgent.Core`, is the folder
of that name under `src/` (the folders are listed in [the repo map](../../../.claude/rules/repo-map.md)).

## The areas

The catalogue is split by area, so each page stays short enough to read in one sitting. Read them in this order if
you're new: the engine first, since everything else is built around it.

| Page | What it covers |
|---|---|
| [The engine](engine.md) | The agent loop, tools, tool search, skills, prompts, delegation to other agents, sequences, model providers, the web the engine reads, files and replay |
| [Usage, costs and budgets](usage-and-budgets.md) | How every model request is measured and priced, the ledger, the running totals, and the budgets that warn, ask or stop |
| [Safety](safety.md) | Approvals, the workspace boundary, running processes safely, the network guards, keys, chat ownership and the open door |
| [Hosts and the API](hosts-and-api.md) | The one builder every host composes through, the CLI, Rider's ACP host, the MCP server, every HTTP route, accounts and stored sessions |
| [Packs and identities](packs-and-identities.md) | The contracts an agent is built from, every pack and its tools, the data feeds, imports and screens |
| [Evals](evals.md) | Eval files, the facts checked in code, the judge, runs, replay and the admin pages |
| [The web](web.md) | The framework's Blazor web: the shared chat, controls, places, themes, the admin, the docs and framework pages, diagrams |
| [Infrastructure](infrastructure.md) | Where everything is stored, logs and traces, CI and releases, packages, Docker, Azure, the test helpers and the tools |
| [Examples](examples.md) | What the repo builds on the framework: the coding agent, the triage team, the guide, the showroom, the starter site |

## What isn't built yet

The catalogue lists what is there today. What comes next lives in the work log's open table and in the roadmap, each
with its id. The ones that change what the framework can do, in the order the roadmap gives them, are these.

| Id | What it adds |
|---|---|
| F42 | Safety and audit: who allowed each recorded call and why, every host's caller, rate limits, the browser's egress proxy, output guardrails, a sandbox for skills the agent writes, and the injection suite |
| F39 | Orchestration, part A: delegation with typed results, a decision in code, hand-off, one policy |
| F189 | The best way to organise agents, measured on a bench |
| F106 | The framework's own track: its example, docs and a side-by-side comparison |
| F74 | The packages hardened for the engine's release |
| F44 | The engine as a product: speed, traces and metrics |
| F180, F181, F183, F184, F6, F11 | A second model when the first keeps failing, a usage unit of the site's own, a hard limit that reserves a request's cost first, budgets shared across copies of a site, cost estimates before a run, and the ledger checked against the bill |
| F43 | Accounts and tenants used by the agent API (durable sessions, its first child, is built) |
| F157, F190 | Google per tenant, and agent tasks on a schedule |
| F36, F45, F9, F10, F15 | MCP servers as packs, knowledge and retrieval, long chats, settings per role and session, model limits and local models with one capability record per model |
| F186 | The engine runs its own tool loop in place of `FunctionInvokingChatClient` |
| F192 | An open session switches its model at a turn boundary, on F15's capability record |
| F193 | Our own guidance moves out of the tool results into the principles and instructions |

## The limits you should know about

A few things work differently from what you might expect. Each is in the work log's
[known limitations](../work-log.md#known-limitations), and the page of its area says it again where it matters.

Rider's own tools are found when the ACP host starts, and logged, but an agent can't call them yet: running one needs
a whole MCP client. The ACP host keeps its sessions in memory, so they end when Rider closes it. A turn stops after
10 tool rounds by default. There is no rate limiting of the API yet (F42). Every tool call is in the
audit record with what became of it and its arguments hashed, but not yet who allowed it or why (F42.3.5), and no
pack marks an argument readable yet (F42.3.6). Whether an Ollama
model gets the tools is guessed from its name (`LlmOptions.KnownNoToolsPrefixes`), not asked of the model. A local
model gets a shortened prompt. The main chat model sees an attached photo or PDF as a file a tool can read, not as an
image in its own prompt.

## Keeping it true

This catalogue is only useful while it matches the code. So a feature, fix or cleanup that changes what the framework
can do changes its row here, in the same pull request. A new feature gets a row. A finished one turns from *Partial*
to *Built*. A removed one loses its row. A row says what is there, never how it came to be.

A test holds the part of this that code can check. `CatalogueTests`, in core's tests, reads the catalogue's pages
and fails when a pack, a tool, a package or a route of the API isn't named in them. A tool is named as the model
calls it, such as `Calculate`, a pack and a package by their project, and a route as its verb and whole address,
such as `GET /v1/sessions/{id}`. The routes come from the route tables the hosts' own tests pin to what runs: the
API's, the accounts' and the site's program's, so a route the catalogue leaves out fails by its exact address. What a feature does and its status are for a person to keep true, and the lists a
feature and a fix finish by remind them.

---
[Docs index](../README.md) · Related: [projects/](../projects/README.md), [the roadmap](../../../ROADMAP.md),
[the work log](../work-log.md)
