# Examples

> **Reference.** What this repository builds on the framework, to use it and to prove it: the coding agent, the
> triage team and its orchestrator, the code-review app, the guide, the framework's Orbi, the showroom's three
> businesses and the starter site. Each one, what it shows, and where it lives. **Elsewhere:** the demo's own docs in
> [demos/louis-agent/docs](../../../demos/louis-agent/docs/projects/LouisAgent.Orchestrator.md); the site's in
> [LouisAgent.Site](../projects/LouisAgent.Site.md); how to make your own site in
> [Spawn a site](../guides/spawn-a-site.md).

![The examples: the coding agent and the triage team in the demo, the guide, Orbi and the showroom on the sites, and the starter you copy](diagrams/examples.svg)

None of these is part of the framework itself: core ships no agent ([ADR 0076](../adr/0076-core-ships-no-agent.md)).
Each is an application that picks its identities and packs, names its model and starts a host, exactly as yours
would. They are here for two reasons. They are how the framework is used every day, so a gap shows up as soon as it
matters. And each one proves a part of the framework from outside, the way a customer would meet it.

The page starts with the demo, the coding agent's world. The sites, the public face, come next, and the page ends
with the starter you copy to begin your own.

## The demo: louis-agent itself

`demos/louis-agent/` holds the agent the framework is built with, and the team that fixes a service's errors. It has
its own config, Docker, skills and tests.

| Example | What it is, and what it shows | Status | Where it lives |
|---|---|---|---|
| The coding agent | An agent that works in a repository with the Files, Git, DotNet, Shell and Web packs, writes its own skills for a person to approve, and waits for a person's yes before a push (`AskBeforePush`), running everything else. It shows one agent reached from every host, and a host's own approval policy. | Built | `demos/louis-agent/identity/LouisAgent.Identities.Coding` |
| Its hosts | The same catalogue in four programs: the CLI, Rider's ACP host, the API and the MCP server | Built | `demos/louis-agent/hosts/LouisAgent.CodingCli`, `.CodingAcp`, `.CodingApi`, `.CodingMcp`, `LouisAgent.Coding.Catalog` |
| The code-review app | The coding agent's web app: the chat, the admin with the Git and Files packs' own views, the account pages, and three themes, glass, flat and a retro one of its own | Built | `demos/louis-agent/web/LouisAgent.CodeReview` |
| The triage team | A triage agent with three subagents, a sorter, an investigator and a reviewer, on the Triage, Files, Git and DotNet packs: a case is sorted to a department, investigated, reviewed and decided, each step a typed result | Built | `demos/louis-agent/identity/LouisAgent.Identities.Triage` |
| The orchestrator | A second agent on the same core that watches one service's error log, decides from a runbook per API method what each error needs, has louis-agent fix the ones the runbook allows, and checks the work itself; it never edits code | Built, a proof of concept | `demos/louis-agent/hosts/LouisAgent.Orchestrator` |
| Evals | The coding agent has two eval files, one of them a trap for the skills it writes; the triage team has one | Built | beside each identity, `*.eval.json` |

## The sites

`src/site/` holds the framework's own websites. It is the one place in `src/` that uses packs and identities, and
nothing else in `src/` references it.

| Example | What it is, and what it shows | Status | Where it lives |
|---|---|---|---|
| louis-agent.dev | The site that sells: its pages, its admin and the guide in its corner, all built from the framework's controls | Built | `src/site/LouisAgent.Site`, its host `LouisAgent.SiteApi` |
| The guide | The site's agent, on the Docs, Leads and Site packs: it answers from the docs, shows places on the page, asks a visitor structured questions and passes a lead on | Built | `src/site/LouisAgent.Identities.Guide`, its package `LouisAgent.Agents.Guide` |
| The showroom | Three made-up businesses a visitor tries: Seemeeu guesthouse, Wheatfield kitchen and Koringland attorneys, each its own agent the guide can hand a visitor to, in a window on the page | Built | `src/site/LouisAgent.Identities.Showroom`, `LouisAgent.Agents.Showroom` |
| framework.louis-agent.dev | The framework's own site: its pages opted in from `LouisAgent.Web.Framework`, and its own host | Built | `src/site/LouisAgent.SiteFramework`, `LouisAgent.SiteFrameworkApi` |
| Orbi | The framework's agent, docked beside the framework's pages, on the Docs and Site packs | Built | `src/site/LouisAgent.Identities.Framework`, `LouisAgent.Agents.Framework` |
| /now | A report of the work going on, read from GitHub and kept 15 minutes, served by both sites' hosts | Built | `src/site/LouisAgent.SiteNow` |
| Evals | The guide and Orbi each have an eval file | Built | beside each identity, `*.eval.json` |

## The starter

| Example | What it is, and what it shows | Status | Where it lives |
|---|---|---|---|
| The smallest site | A site and its API program with nothing but what a site must hold, made with `dotnet new louis-site` | Built | `demos/starter/` |
| The sample agent | The smallest agent as one package with one `Add` method | Built | `src/tests/packages/LouisAgent.Agents.Sample` |
| The bill checker | A phone app that reads a municipal account from a photo or a PDF and checks every line, the first product built only on the framework | Planned (F171) | |

---
[Docs index](../README.md) · Related: [the catalogue](README.md), [Packs and identities](packs-and-identities.md),
[Spawn a site](../guides/spawn-a-site.md)
