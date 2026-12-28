# Project design docs

![The project design docs: one per project, for the engine, the hosts, the web, identities and packs, evals and tests, and the developer tools](diagrams/README.svg)

One design doc per project in the solution: what it's for, how it works, its parts, its settings, how to extend it,
how it's tested, and its limits, with the pictures its kind of project asks for: its overview and its interface
design always, and what its kind adds, such as a library's main path or where a host runs. Its opening quote says
its kind and what it shows beyond that ([Draw a diagram](../guides/draw-a-diagram.md#step-3-link-it)). For the whole system at once, read [Architecture](../architecture/README.md) first; come here
when you're about to change a particular project. Each project's `.csproj` links its design doc and its how-to from
[Guides](../guides/README.md), so both show under `src/docs/` in the IDE's solution explorer.

## The projects

| Project | Kind | In one line | Doc |
|---|---|---|---|
| `LouisAgent.Core` | Class library | The engine: the tool loop and its guards, skills and prompts, usage, the seam to a model's provider, bootstrap; names no product, and ships no tool and no model SDK (CL15, ADR 0076) | [core](LouisAgent.Core.md) |
| `LouisAgent.Core.Web` | Class library | Web access on core (CL33): the browser, the fetcher, the robots policy, search, rendering and the recorders; a program names it on the builder, `agent.Web()` | [core.web](LouisAgent.Core.Web.md) |
| `LouisAgent.Core.Telemetry` | Class library | Telemetry on core (CL33): the OpenTelemetry tracer and exporter and the collector's log sink; a program names it on the builder, `agent.Telemetry()` | [core.telemetry](LouisAgent.Core.Telemetry.md) |
| `LouisAgent.Core.Audit.Mongo` | Class library | The audit record kept in MongoDB or Azure DocumentDB, behind core's store seam: one document per line, its place its `_id`, a writer's lease and recovery at open; a program names it on the builder, `agent.MongoAudit()`, and `Agent:AuditStore` picks it | [core.audit.mongo](LouisAgent.Core.Audit.Mongo.md) |
| `LouisAgent.Core.Mcp` | Class library | Another MCP server's tools as an agent's own, on core: the servers a host's settings name, each a toolset held to the hash a person set, asked as the host starts and again after; a program names it on the builder, `agent.AddMcpServers()` | [core.mcp](LouisAgent.Core.Mcp.md) |
| `LouisAgent.Core.Anthropic` | Class library | Claude on core (CL57): the provider strategy, the cache-write mapper, the two prompt-cache markers; a program names it on the builder, `agent.Anthropic()` | [core.anthropic](LouisAgent.Core.Anthropic.md) |
| `LouisAgent.Core.Ollama` | Class library | A local model through Ollama on core (CL57), with the long timeout a small GPU needs | [core.ollama](LouisAgent.Core.Ollama.md) |
| `LouisAgent.Core.OpenAi` | Class library | Any server that speaks OpenAI's chat API, on core (CL57) | [core.openai](LouisAgent.Core.OpenAi.md) |
| Puls, in [its own repository](https://github.com/bosbevk/puls) | Identity, packs, web app and programs | The general assistant in Afrikaans, built on the framework's packages from outside this repository: its identity, its recipes, shop prices and where-to-buy packs, its site and its programs, there as `Puls.*` (F166.3) | [puls](https://github.com/bosbevk/puls) |
| `packs/tools/LouisAgent.Packs.Calculator` | Class library | Sums worked out in code: the `calculator` toolset's `Calculate` | [pack.calculator](../../../packs/docs/projects/LouisAgent.Packs.Calculator.md) |
| `packs/tools/LouisAgent.Packs.Docs` | Class library | A project's own docs, read-only: the `docs` toolset's `ListDocs`, `ReadDoc` and `SearchDocs` under `Packs:Docs:Root` (F109.3) | [pack.docs](../../../packs/docs/projects/LouisAgent.Packs.Docs.md) |
| `packs/tools/LouisAgent.Packs.Triage` | Class library | What an agent team triages a service's errors with (F106.3.1): the error feed, a run's recorder, the roles' typed endings (`ReportInvestigation`, `ReportReview`, `DecideCase`), a case raised to a person, a run read back, departments as YAML | [pack.triage](../../../packs/docs/projects/LouisAgent.Packs.Triage.md) |
| `src/site/LouisAgent.Identities.Framework` | Class library | Who the framework Orbi is (F164.2): the agent docked beside the framework's own pages, one voice on the docs and site packs | [identity.framework](LouisAgent.Identities.Framework.md) |
| `src/site/LouisAgent.Identities.Guide` | Class library | Who the framework's guide is (F109.3, F124): the guide in its website's corner, one voice on the docs, leads and site packs | [identity.guide](LouisAgent.Identities.Guide.md) |
| `src/site/LouisAgent.Identities.Showroom` | Class library | Three made-up businesses' agents for the demo pages (F128.2): a restaurant, a law practice and a guesthouse (F127.1), each a voice on the leads pack | [identity.showroom](LouisAgent.Identities.Showroom.md) |
| `src/site/LouisAgent.Site`, `src/site/LouisAgent.SiteApi` | Blazor WebAssembly app, and its host | louis-agent.dev (F124): the site that sells websites with agents, its showroom, the CV and *What's new* at `/now`, and the host whose catalogue is the guide, open to visitors, then the showroom behind the key | [site](LouisAgent.Site.md) |
| `src/site/LouisAgent.SiteFramework`, `src/site/LouisAgent.SiteFrameworkApi` | Blazor WebAssembly app, and its host | The framework's own site (F164.1), for framework.louis-agent.dev: the framework's pages in the docs layout, flat alone, the framework Orbi docked beside them, its `/now` page, and a host that serves and draws them; on :5084 | [site-framework](LouisAgent.SiteFramework.md) |
| `src/site/LouisAgent.SiteNow` | Class library | The `/now` report both sites' hosts serve (F172): the public work feed and three weeks of commits read live from GitHub, kept 15 minutes behind `GET /v1/site/now`, with an optional read-only token | [site-now](LouisAgent.SiteNow.md) |
| `packs/tools/LouisAgent.Packs.Files`, `.git`, `.dotnet`, `.shell`, `.web` | Class libraries | The general packs, the tools any agent may want, one pack each: files, git, `dotnet`, scripts in a shell, web search and fetch (the coding agent loads all five) | [general packs](../../../packs/docs/projects/general-packs.md) |
| `packs/tools/LouisAgent.Packs.Leads` | Class library | How an agent tells the owner someone is interested: the `leads` toolset's `SendLead`, a sender behind a seam (F112) | [pack.leads](../../../packs/docs/projects/LouisAgent.Packs.Leads.md) |
| `packs/tools/LouisAgent.Packs.Site` | Class library | How an agent acts on the page: it takes a visitor to a place, shows a card, offers choices and asks with a form, each checked here and drawn by the web's widget (F117, F127.4) | [pack.site](../../../packs/docs/projects/LouisAgent.Packs.Site.md) |
| `packs/web/LouisAgent.Packs.Files.Web`, `.git.web` | Razor class libraries | A pack's own screens, apart from its tools so someone can take the tools without them (ADR 0086) | [general packs](../../../packs/docs/projects/general-packs.md) |
| `demos/louis-agent/identity/LouisAgent.Identities.Coding` | Class library | Who the coding agent is: its voice and its mode | — (to write) |
| `demos/louis-agent/identity/LouisAgent.Identities.Triage` | Class library | The triage team as one identity (F106.3.2): a manager with a sorter, an investigator and a reviewer, each ending with a typed tool of the triage pack | [identity.triage](../../../demos/louis-agent/docs/projects/LouisAgent.Identities.Triage.md) |
| `demos/louis-agent/hosts/LouisAgent.Coding.Catalog`, `LouisAgent.CodingCli`, `-acp`, `-mcp`, `-api` | Class library, and programs | The coding agent's catalogue (the one project that references its identities and packs) and its programs, each naming what the framework's host loads | [the coding agent's docs](../../../demos/louis-agent/docs/README.md) |
| `demos/starter/web/LouisAgent.Starter`, `demos/starter/hosts/LouisAgent.Starter.Api` | Blazor WebAssembly app, and its program | The smallest site on the framework's web, and what `dotnet new louis-site` makes | [Spawn a site](../guides/spawn-a-site.md) |
| `src/engine/LouisAgent.Abstractions` | Class library | The contracts a pack, an identity and the engine share, and what they all use: the workspace and secret-file rules, the one process runner, the message texts, the web's interfaces the pack contract names and a site's focus rule (`SiteFocuses`); it names no pack and references only `LouisAgent.Choices` | [abstractions](LouisAgent.Abstractions.md) |
| `src/engine/LouisAgent.Core.Web.Abstractions` | Class library | The web's shared parts beyond those interfaces: its texts, the providers a host names, the page readers, the exceptions and the stand-ins; on the contracts alone, so the web pack may take it | [core-web-abstractions](LouisAgent.Core.Web.Abstractions.md) |
| `src/hosts/LouisAgent.Cli` | Library, and a package | Chat with the agent in a terminal; a demo's program starts it, or one of your own from the package | [cli](LouisAgent.Cli.md) |
| `src/hosts/LouisAgent.Acp` | Library (stdio); a demo's program starts it | The agent inside JetBrains Rider's AI chat (Agent Client Protocol) | [acp-server](LouisAgent.Acp.md) |
| `src/hosts/LouisAgent.Api` | Library (ASP.NET Core); a demo's program starts it | HTTP API with streamed answers, workspace and git endpoints; serves the web app | [api](LouisAgent.Api.md) |
| `src/hosts/LouisAgent.Accounts` | Library (ASP.NET Core); a demo's program adds it beside the API | Sign-in, registration and profiles on ASP.NET Core Identity, one account a person and a membership for each tenant they are in, EF Core on SQL Server; the `/account` routes (F61) | [accounts](LouisAgent.Accounts.md) |
| `src/hosts/LouisAgent.Accounts.Contracts` | Class library | The records the accounts routes send and read, so the browser app reads what the server writes (ADR 0045) | [accounts](LouisAgent.Accounts.md) |
| `demos/louis-agent/web/LouisAgent.CodeReview` | Blazor WebAssembly | The coding agent's browser app: a thin chat page on the framework's frame, with the files and git packs' screens | [web](../../../demos/louis-agent/docs/projects/LouisAgent.CodeReview.md) |
| `src/hosts/LouisAgent.Mcp` | Library (stdio or ASP.NET Core); a demo's program starts it | Hands the agent's tools to any MCP client (no model of its own) | [mcp-server](LouisAgent.Mcp.md) |
| `demos/louis-agent/hosts/LouisAgent.Orchestrator` | Console app | A second agent that watches a service's errors and has louis-agent fix them (POC) | [orchestrator](../../../demos/louis-agent/docs/projects/LouisAgent.Orchestrator.md) |
| `src/tools/LouisAgent.AuditCheck` | Console app (developer tool) | Reads an audit folder back with core's verifier and says in words whether its record is one unbroken chain, by writer and claim, and what it can't prove; exits 0, 1 or 2 | [audit-check](LouisAgent.AuditCheck.md) |
| `src/tools/LouisAgent.UsageProbe` | Console app (developer tool) | Prints what a provider reports as token usage and what the ledger makes of it | [usage-probe](LouisAgent.UsageProbe.md) |
| `src/tools/LouisAgent.FilmExport` | Console app (developer tool) | Exports the site's films to WebP for the README, so a stale export fails a test (ADR 0077) | [Change the site](../guides/change-the-site.md#export-the-films) |
| `src/evals/LouisAgent.Evals` | Class library | The evals (ADR 0134): an eval file of conversations read into records and found beside its agent, the seven facts code tells and the judge that marks a criterion, and a run played over the sessions API, kept as one file and replayed from its recording | [evals](LouisAgent.Evals.md) |
| `src/evals/LouisAgent.Evals.Contracts` | Class library | A run's records, from what happened in a turn to its marks and the API's rows, on nothing of ours so a browser page can read them (ADR 0045) | [evals.contracts](LouisAgent.Evals.Contracts.md) |
| `src/hosts/LouisAgent.Api.Evals` | Class library | The eval routes a site's API maps: a run started behind the admin key, played in the background one at a time, and followed at its own address | [api.evals](LouisAgent.Api.Evals.md) |
| `src/hosts/LouisAgent.Api.Budgets` | Class library | The budget routes a site's API maps behind the admin key: budgets kept in memory or MongoDB, and what was spent beside them, from the ledger | [api.budgets](LouisAgent.Api.Budgets.md) |
| `LouisAgent.Choices` | Class library | `SettingChoice` and `[WireName]`: the one parser for a name that is an enum member; references nothing ([ADR 0043](../adr/0043-repeated-names-are-enums.md)) | — (to write) |
| `LouisAgent.SessionStream` | Class library | Reads a session's server-sent events into records, for core's sub-sessions and the web apps; holds the session wire's requests and replies as shared records (`Wire/`, F127.3.1, ADR 0117), so core, the API and the web send and read one shape; and the pace an answer's words show at (`Pacing/WordPace`, F155), where more than the web can read it | — (to write) |
| `src/hosts/LouisAgent.Api.Contracts` | Class library | The API's replies and bodies as records, and each wire's options object, shared by the API and its clients ([ADR 0045](../adr/0045-typed-answers-and-a-shared-contract.md)), and what a site's web and its host agree on: `SitePageAssemblies`, the pages its areas bring, and `ISiteFiles`, the site's own files read by path | — (to write) |
| `src/web/LouisAgent.Web` | Razor class library | What every site shares: the chat's and the admin's frames, a pack's screens, chat models, the API client, markdown, usage and currency | [LouisAgent.Web](LouisAgent.Web.md) |
| `src/web/LouisAgent.Web.Accounts` | Razor class library, on `LouisAgent.Web` | The account pages, their client, words, styles and passkey script; a site that has accounts opts in (CL30, ADR 0089) | [LouisAgent.Web.Accounts](LouisAgent.Web.Accounts.md) |
| `src/web/LouisAgent.Web.Evals` | Razor class library, on `LouisAgent.Web` and `LouisAgent.Evals.Contracts` | The admin's eval pages, an area a site names with `.Evals()`: the evals' page, a card an eval; a run's page, its number first and its conversations failed first; a conversation's page, turn by turn | [web.evals](LouisAgent.Web.Evals.md) |
| `src/web/LouisAgent.Web.Evals.Public` | Razor class library, on `LouisAgent.Web.Evals` | A run a site publishes with its own files, an area a site names with `.PublicEvals(eval, site)`: the run and its note read from the site's own address, the check every field passes before it is published, and the public addresses of its conversations | [web.evals.public](LouisAgent.Web.Evals.Public.md) |
| `src/web/LouisAgent.Web.Budgets` | Razor class library, on `LouisAgent.Web` and `LouisAgent.Api.Contracts` | The admin's budgets page, an area a site names with `.Budgets()`: what was spent, the form at its own address, one row a budget, all drawn with the framework's controls | [web.budgets](LouisAgent.Web.Budgets.md) |
| `src/web/LouisAgent.Web.Framework` | Razor class library, on `LouisAgent.Web` and `LouisAgent.Web.Docs` | The framework's pages (F164.1): from Overview to Comparison, what they say as records held to the repo, and their pictures; a site turns them on with `.Framework()` | [web.framework](LouisAgent.Web.Framework.md) |
| `src/web/LouisAgent.Web.Docs` | Razor class library, on `LouisAgent.Web` | The docs' parts (F164.1): `.Docs(address)`, a link to a doc by its path in the repo, and the pages in reading order with their menu and page turns | [web.docs](LouisAgent.Web.Docs.md) |
| `src/web/LouisAgent.Web.Places` | Razor class library, on `LouisAgent.Web` | Every place's own address (F164.1, ADR 0107): `.Places(home, site)`, the router's catch-all and the page's own layout for a place | [web.places](LouisAgent.Web.Places.md) |
| `src/web/LouisAgent.Web.Themes` | Class library, on `LouisAgent.Web` | The themes a site can offer (F151.2, ADR 0124), a folder each: glass and flat, named `.Glass()` and `.Flat()` among a site's areas; values only, naming no component | [web.themes](LouisAgent.Web.Themes.md) |
| `src/web/LouisAgent.Diagrams`, `src/web/LouisAgent.Diagrams.Engine`, `src/tools/LouisAgent.DocDiagrams` | Two class libraries (plain C#), and their console tool | Diagrams drawn from data (CL60.1), as two projects (CL65.1): what a diagram is, its kinds, records and reader, and the engine that builds one as an SVG with a light and a dark look; the site's `GraphView` and the tool that draws every docs picture use them | [diagrams](LouisAgent.Diagrams.md) |
| `src/tests`, `demos/*/tests`, `packs/tests` | NUnit | The tests of core, the API's sessions, the orchestrator, the ACP server, the coding catalogue's prompts and goldens, the packs and the rules every pack keeps, and the web projects (bUnit); `src/tests/shared/LouisAgent.Testing` and `src/tests/web/LouisAgent.Web.Testing` hold the fakes they share, and `src/tests/shared/LouisAgent.Abstractions.Testing` the checks on message enums | [tests](tests.md) |

## How they depend on each other

An arrow means "references".

![How the projects depend on each other: the programs, core and what runs on it, identities, packs and the contracts](diagrams/README-how-they-depend-on-each-other.svg)

A pack or an identity references only the contracts, and core references no pack, identity or host, so only what picks the packs knows them all. Behaviour lives in core, and every host is a thin
adapter between its protocol and `AgentEngine`.

![How the web projects depend on each other: the programs, the sites, packs/web, the framework's web and the API](diagrams/README-how-they-depend-on-each-other-2.svg)

**The diagrams leave a few things out,** to stay readable. They leave out the test projects, and the small shared
projects: `LouisAgent.Choices`, `LouisAgent.SessionStream` and
`LouisAgent.Api.Contracts`. They don't show that the orchestrator and the usage probe are programs of their own,
which no demo's program starts, or the orchestrator's reference to the coding identity. And they don't show the calls
at run time on the engine's side: the API opens sub-sessions on a peer, and the orchestrator opens
sessions on the API, all over HTTP and SSE.

## Where each one runs

| Project | Run it with | Docker service |
|---|---|---|
| core | (library) | — |
| cli | `dotnet run` in `demos/louis-agent/hosts/LouisAgent.CodingCli` | `local-agent` |
| acp-server | Rider starts it per chat | `acp-server` (`up.ps1 run --rm -T acp-server`) |
| api + web | `up.ps1 up -d api` → http://127.0.0.1:5082 (`API_PORT`) | `api` |
| mcp-server | an MCP client starts it (stdio), or HTTP with `Mcp:Transport` set to `http` | `mcp-server` |
| orchestrator | `dotnet run --project demos/louis-agent/hosts/LouisAgent.Orchestrator` | — |

## Each doc covers

Every project doc keeps the same sections, by the same names, so you find things in the same place in each one.

**Purpose** says what the project is for and who uses it. **How it works** tells the main path as a story, one
numbered part after another (`### 1. Starting up`), with each picture beside the part it explains. **Structure** is
the lookup: every file and folder, and the types you meet most. **Configuration** lists the settings, **Extending it**
says how to add to it, **Tests** says where the tests are and what they hold, and **Limits and plans** says what it
can't do yet, with links to [features](../features/README.md). **Related docs**
closes it.

*Purpose* and *How it works* talk the way a friend would explain it, in short paragraphs. The sections after them
are for looking things up.

---
[Docs index](../README.md) · Next: [LouisAgent.Core](LouisAgent.Core.md)
