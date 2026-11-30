# F140 A host names its parts with one builder

![A host names its parts with one builder: one call on .NET's host builder, the host's parts with bare names, what goes into the catalogue with Add names, and the stages UseLouisAgent runs in order](diagrams/F140-one-builder-overview.svg)

> **Plan, approved by Louis on 2026-11-29** ("approved, do it unattended"). A parent with three children, each its own plan, branch, pull
> request, done-when and write-up. This page holds the shape every child keeps, Louis's picks, and the children.
> Each child's plan is written when it starts, from the real signatures of the code it changes.

## Context

**What Louis asked.** On 2026-11-12, after ADR 0120 took the hand-wiring out of the sites: "is there a feature to
move the core to a builder pattern?", and then "do it". On 2026-11-29 he set the aim: "we have to make it easy for
devs to work with, to add an agent and to configure a host", and "we have to make everything in this builder
pattern". He placed it "after f7", and F7 closed with #596.

**What a host does today.** Seven programs build an agent, and each one wires it by hand. The coding agent's API is
55 lines with 14 `using`s. It lists its three model providers, builds a `HostServices` and an `AgentHostContext`,
calls four `AddLouisAgent…` methods with the context passed to each, and calls two `Use…` methods in an order only
a comment holds: the accounts before the key, since the key check takes a signed-in person in its place. Then it
reads the admin key by hand and makes six `Map…` calls. louis-agent.dev's host and the framework site's host do the
same with small differences, and the starter does it again. The CLI, the ACP server and the MCP server each take a
catalogue and a `HostServices` that list the same providers once more.

**What was read.** Microsoft's guide to the .NET generic host, which recommends `IHostApplicationBuilder` for new
projects and is implemented by both `WebApplicationBuilder` and `HostApplicationBuilder`. Microsoft's
dependency-injection guidance, whose convention for a library is one `Add{Group}` extension method that registers
everything a feature needs. The interface's own page, which puts it in `Microsoft.Extensions.Hosting.Abstractions`,
version 10.0.14 for net10.0. The repo's own pattern, `AddSiteAreas(areas => areas.Chat().Admin().Packs())`, a
Builder the web side already uses (F127.6). F106.1's plan, which sketched `LouisAgentBuilder` with `AddPack`,
`AddIdentity` and `AddCatalog` and is taken in here. And the draft of the third child, *an agent is one Add
method*, with Louis's four picks for it.

**One risk, found on the way.** A generic host logs to the console's stdout by default, and stdout is the protocol
for the ACP and MCP servers. The MCP host already moves its logs to stderr inside its own host. F140.1's first step
proves a console host on the builder writes nothing to stdout, and the child stops there if it can't.

## Louis's picks

**2026-11-13, three picks of three.** The shape is areas in one lambda, as the web side's `AddSiteAreas` is, over
Microsoft's chained `Add…` calls and over a preset per kind of host. The order comes from each part naming its
stage (who you are, the key, files, pages, routes), and `UseLouisAgent` runs the stages in a fixed order, so a
wrong order can't be written; over "the order you name them, checked" and over "the builder knows each part by
name". The scope is every host, web or not, as a parent with children.

**2026-11-29, three more.** The builder hangs on .NET's **`IHostApplicationBuilder` everywhere**, so a web host and a
console host call the same method; over a builder in core with a web layer beside it, and over
`IServiceCollection` as F106.1 had it. The **names** follow one rule, in his words: "use bare names for
configuring host parts and Add for registering agents, packs and identities into the agent catalogue. Don't let
the distinction drift based on personal naming preference." That keeps the third child's `agent.AddPuls()`. And
the **package**: core references `Microsoft.Extensions.Hosting.Abstractions`, over a `LouisAgent.Hosting` project
of its own and over ASP.NET's framework in core. The CLI's and ACP server's libraries add
`Microsoft.Extensions.Hosting` to create their builder; MCP and the web hosts have it already through ASP.NET.

**2026-11-29, from the plan's review.** A pack with settings is **added by the host as an instance**, in his words
"option 1, with removal of the new() constraint as a required part of the implementation. It preserves your existing
pack model and keeps the agent's Add method free of settings." He picked it over settings registered by their
options type, which changes the pack contract, and over every pack reading its own settings from the environment,
which ends passing settings in code.

## Design

### What a program becomes

A web host names its parts and its catalogue once, then lets the framework run them:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(agent => agent
    .Anthropic().Ollama().OpenAi()
    .Web().Telemetry()
    .Api().Accounts(AccountsOptions.FromEnvironment()).Evals().Budgets()
    .Site<LouisAgent.CodeReview.App>()
    .AddCatalog(CodingCatalog.Create()));
var app = builder.Build();
app.UseLouisAgent();
app.Run();
```

A console host is the same call on .NET's own console builder:

```csharp
var builder = Host.CreateApplicationBuilder(args);
builder.AddLouisAgent(agent => agent.Anthropic().Web().Telemetry().AddCatalog(CodingCatalog.Create()));
await builder.Build().RunCliAsync(args);
```

The names follow Louis's rule. A **part of the host** is bare: a model provider (`Anthropic()`), a service
(`Web()`, `Telemetry()`), a web area (`Api()`, `Accounts(…)`, `Site<App>()`). **What goes into the catalogue** takes
`Add`: `AddCatalog(…)`, `AddPack<T>()`, `AddIdentity<T>()`, and an agent's own method, `AddPuls()`. A test in F140.1
holds the rule on every method the builder and its extensions offer, so the line can't drift.

### The stages

Each web part names the stage it belongs to, and `UseLouisAgent()` runs the parts stage by stage, in the order the
stages are declared: **who you are** (the accounts), **the key**, **files** (the static assets), **pages** (the
site, and a site's own moved pages), **routes** (the API, the accounts' routes, and the host group's routes, where
the evals, the budgets and a site's own routes sit). Within a stage the parts run in the order the program named
them. So the accounts always come before the key, whatever order a program writes, and the comment that holds it
today goes. The admin key that two parts need is read once, by the builder, not by each program.

### The two phases of a part

A web part does its work in two phases, and the types keep them apart. **Registering** happens inside
`AddLouisAgent`, before the host is built: a part gets the builder's `IServiceCollection` and adds its services,
its options and what it depends on. **Using** happens inside `UseLouisAgent`, after the host is built: a part gets
the `WebApplication` and adds its middleware, its files, its pages or its routes. So `HostPart` has two members, one
taking only the services and one taking only the app, and a part that needs both, as the accounts do, fills both.
A part can't map a route while registering, since it is never given the app then, and it can't register a service
while using, since ASP.NET refuses a change to the services once the host is built. A test holds each half: a part
registered after `Build()` throws, and `UseLouisAgent` before `AddLouisAgent` says what is missing.

### The catalogue, one source or the other

A host gives its catalogue one way. `AddCatalog(…)` hands over a whole catalogue built elsewhere, as the coding demo's
`CodingCatalog.Create()` is. `AddPack(…)`, `AddPack<T>()`, `AddIdentity<T>()` and an agent's own `Add…()` build one
through the builder. The two are never mixed: a builder given both refuses at start-up and says which it was given,
as F106.1 had it, so a catalogue is never quietly merged, replaced or doubled.

### Packs with settings, and a pack asked for twice

A pack is added by **its instance or its type**. A host adds a pack that has settings as an instance it builds, with
the settings it owns: `agent.AddPack(new DocsPack(DocsOptions.FromEnvironment()))`. An agent's `Add…()` only ever
asks by type, `AddPack<DocsPack>()`, and passes no settings. `AddPack<T>()` has **no `new()` constraint**: at
start-up a type is resolved to the instance the host added for it, else built from its parameterless constructor,
else it stops the host with the pack's name and the settings it needs. Three rules hold the rest, each with its
test:

| The case | What happens |
|---|---|
| The same pack type asked for by two agents, or by an agent and the host | One instance, the host's when it added one |
| The host adds two instances of the same pack type | Start-up stops, naming the pack: never the first one silently |
| Two different pack types that claim the same toolset name | Start-up stops, as the catalogue already refuses a name twice |

### The admin key

The admin key is read **once**, by the API's part as it registers, inside `AddLouisAgent` and after
`AgentHost.Build` has loaded the `.env` files, from the same place it is read today (`AdminOptions.FromEnvironment()`
in `LouisAgent.Api`, the environment and the `.env` files). Core can't read it, since `AdminOptions` is the API's.
The part registers the result as a singleton, and every part that needs it, the API's admin routes, the evals' and
the budgets', takes it from the services, so no part and no program reads the environment for it again. With no key
set it stays as today: every admin route answers 403 and says what to set (`AdminGateFilter`), so the admin fails
shut.

### What stays

`AgentHost.Build`, `AgentCatalog` and `HostServices` stay public, as the escape hatch for a host that wants its
parts by hand, and the builder calls them. Nothing the model reads changes, so no golden file moves. The settings
are read from the environment and the `.env` files as today.

### The interface design

![F140 one builder: the interface design](diagrams/F140-one-builder-interface-design.svg)

The names are the parent's sketch: each child writes its own from the code it changes, and a name it changes is
said in its plan.

### The architecture

![F140 one builder: the architecture](diagrams/F140-one-builder-architecture.svg)

### Communication: a web host starts

![F140 one builder: a web host starts](diagrams/F140-one-builder-communication-a-web-host-starts.svg)

### Objects in memory: a web host

![F140 one builder: a web host in memory](diagrams/F140-one-builder-objects-in-memory-a-web-host.svg)

### Namespace map, by child

| Type | Folder | Namespace | Child |
|---|---|---|---|
| `LouisAgentBuilder` | `src/engine/LouisAgent.Core/Hosting/Builder/` | `LouisAgent.Core.Hosting.Builder` | F140.1 |
| `AddLouisAgent` on `IHostApplicationBuilder` | `src/engine/LouisAgent.Core/Hosting/Builder/` | `LouisAgent.Core.Hosting.Builder` | F140.1 |
| `Anthropic()`, `Ollama()`, `OpenAi()` | each provider's project root | `LouisAgent.Core.Anthropic` and the others | F140.1 |
| `Web()`, `Telemetry()`, `RiderTools()` | `LouisAgent.Core.Web`, `.Core.Telemetry`, `.Acp` | their projects' roots | F140.1 |
| `RunCliAsync`, `RunAcpAsync`, `RunMcpAsync` | `src/hosts/LouisAgent.Cli`, `.Acp`, `.Mcp` | their projects' roots | F140.1 |
| `HostPart`, `HostStage` | `src/hosts/LouisAgent.Api/Hosting/` | `LouisAgent.Api.Hosting` | F140.2 |
| `Api()`, `Site<App>()`, `UseLouisAgent()` | `src/hosts/LouisAgent.Api/Hosting/` | `LouisAgent.Api.Hosting` | F140.2 |
| `Accounts(…)`, `Evals()`, `Budgets()` | each library's root | `LouisAgent.Accounts`, `LouisAgent.Api.Evals`, `LouisAgent.Api.Budgets` | F140.2 |
| an agent's `Add…()` | the agent's identity project | its own | F140.3 |
| the tests | mirrored under `src/tests/` | as their folders | each child |

`HostPart` and `HostStage` sit in the API, not core: a stage runs on a `WebApplication`, which core can't name, and
the console hosts have no stages.

### What is reused

`AgentHost.Build` and the catalogue's own checks build what the builder collected. `AddSiteAreas` and
`SiteAreasBuilder` are the pattern the host side copies, a Builder (Gang of Four) with a Fluent Interface (Fowler).
.NET's generic host runs every program. The one new package is `Microsoft.Extensions.Hosting.Abstractions` in core,
by Louis's pick, and `Microsoft.Extensions.Hosting` in the CLI's and ACP server's libraries, which is the same
package family.

## Children

| Child | What it builds | Done when |
|---|---|---|
| **F140.1** The builder, and every console host on it | The stdout gate first; `LouisAgentBuilder` in core with `AddCatalog` or `AddPack` (by instance or type, no `new()`) and `AddIdentity`, the three pack rules and the one-source rule; `builder.AddLouisAgent(…)` on `IHostApplicationBuilder`; the bare provider and service parts in their own projects; the CLI, ACP and MCP libraries run the host the builder made; the three console programs move; the name rule's test; F106.1's plan folded in | The three console programs are one `AddLouisAgent` call each, nothing reaches stdout but the protocol, and the name rule's test holds |
| **F140.2** The web host's parts in their stages | The stage regressions first, on the old hosts; `HostPart` with its two phases and `HostStage`; `Api()`, `Accounts(…)`, `Evals()`, `Budgets()`, `Site<App>()` and a site's own routes as parts; `app.UseLouisAgent()`; the admin key read once; the four web programs move | Each web program is one `AddLouisAgent` call and one `UseLouisAgent`, the accounts come before the key whatever the order written, and the site tests that start the programs stay green |
| **F140.3** An agent is one Add method | The draft's plan, [an agent is one Add method](F140-an-agent-is-one-add-method.md): an agent's package adds its identity and its packs, a pack asked for twice is held once, the proof from outside the repo, the starter on it | A project outside the repo installs one agent package and adds it with one line |

They go in that order, one pull request at a time.

## Verification

Each child runs the tests of what it touched while it builds, and the full suite of unit tests before its pull
request, with `main` merged in. No golden file may change: nothing the model reads moves.

**Gates and regressions.** F140.1's first step is the stdout gate: a console host built through the builder writes
nothing to stdout but its protocol, and the child goes no further until it holds. F140.2 adds a regression test
for each stage before it moves a program, run against a host built the old way and the new: a signed-in person
passes the key (who you are before the key), a call with no key is refused, the static assets and a page answer,
an admin route answers 403 with no admin key and 200 with it, and the evals' and the budgets' routes answer as
before. Each must pass on the old host first and on the new one after.

The free check by hand is each program run locally after its child: `/v1/info` answers with the same catalogue as
before, the sites' pages draw at `:5083` and `:5085`, the admin signs in, and the CLI answers a prompt. No paid run:
nothing here asks a model a question it didn't before.

**Done when:** every one of the seven programs builds its agent with one `AddLouisAgent` call, the web ones with one
`UseLouisAgent`; no program lists its providers twice, orders middleware by a comment or reads the admin key; and an
agent ships as one package a host adds with one line.

## Concepts

The **composition root**, Mark Seemann's name for the one place a program says what it is made of. Today each
program is its own hand-written root, and after F140 it is one call. The **Builder** and the **Fluent Interface**
let a library add its part from outside, as .NET's own `AddAuthentication().AddCookie()` does. A **stage** turns an
order that was a comment into an order the code holds. It sits under skill 20, Extensibility, in
[GOAL.md](../GOAL.md), and serves skill 18, testing and shipping: a framework a stranger can start.

## Approved during the build

**2026-11-29, from #604's review (F140.1).** Four picks that reach past F140.1:

- **C1, the .env files load inside `AddLouisAgent`**, before the program's lambda runs, and the host's configuration is
  reloaded in place: "That is the correct lifecycle point, and it fixes both the settings-pack problem and F140's
  admin-key contract without sacrificing lazy context construction." So the admin key F140.2's API part reads in its
  register phase sees the `.env` files.
- **C2, a console host owns the host's lifecycle**: the CLI and the ACP server start the host, run, then stop and
  dispose it, even on a failure. The MCP server's second host stays as a named exception in F140.1, and **F140.2 must
  remove it**, in his words: "Make removing this second host an explicit F140.2 requirement. Its registration phase must
  allow the MCP SDK to register its services on the original builder, so the MCP server can run from the same host."
- **C3, `AddLouisAgent` owns the host's logging**: a provider added before it is removed, one added after it stays, and
  in F140.2 the ASP.NET hosts' lines go through core's pipeline too.
- **C4, MCP's run is tested through a seam**, the function that serves.

**2026-11-30, at F140.2's start.** Two picks on what the design left open:

- **A library extends the builder through `Services`**, as ASP.NET's `AuthenticationBuilder` does: "core owns the
  host lifecycle and dependency-injection container, while each library owns its own registration API."
  `LouisAgentBuilder` carries the host's `IServiceCollection` as `Services`, and `Api()`, `Accounts(…)`, `Evals()`,
  `Budgets()` and `Site<App>()` are extension methods in their own libraries that register their services and their
  `HostPart` there. His three constraints: `HostPart` and `HostStage` stay in the API layer, not core; `UseLouisAgent`
  runs the parts in the fixed stage order, and within a stage in the order they were registered; and a test from
  outside core registers a part through `builder.Services` and proves `UseLouisAgent` runs it, with registration
  before `Build()` and no part changing the services afterwards. The private registrations queue goes: `Console()`
  and every web part register through the same `Services`.
- **A site's own pages and routes are `Pages(…)` and `Routes(…)` parts**: `.Pages(app => app.MapMovedPages())` in
  the pages stage, `.Routes(v1 => v1.MapSiteResume(store, adminKey))` in the routes stage, and `Site<App>()` keeps the
  site's page services and its home. His two rules: the callbacks run at their stages, never while the builder is
  configured; and the route callback is handed the API's own host group, not a new one, so the API's authentication
  and error conventions hold. A site's own `HostPart` class is for when a site's capability becomes a library of its
  own.

**2026-11-30, during F140.2.** Four more picks, each from a card, and what they change in the namespace map above:

- **The accounts' part lives in a bridge project**, `LouisAgent.Accounts.Hosting` (`AccountsPart`, namespace
  `LouisAgent.Accounts.Hosting`), which references the accounts and the API, over the accounts referencing the API
  (it would carry the engine into a project that holds none on purpose) and over the API referencing the accounts (it
  would carry EF Core and SQL Server into every host). By his pick C2 of #612's review it is a package, as the accounts
  and the API are.
- **The MCP program asks `McpHost.CreateBuilder(args)` for its builder**: it loads the `.env` files, reads
  `MCP_TRANSPORT`, and returns .NET's console builder for stdio or a web builder for HTTP; `Mcp()` (`McpPart`, in the
  MCP library's root) registers the SDK on it, and `RunMcpAsync()` runs that one host. Over a program that branches
  on the transport and over always a web builder. By his pick C1 of #612's review the run keeps a test-only seam.
- **The evals' and the budgets' parts sit in a `Hosting/` folder of their own**, `LouisAgent.Api.Evals.Hosting`
  (`EvalsPart`) and `LouisAgent.Api.Budgets.Hosting` (`BudgetsPart`), not in their libraries' roots, since the evals'
  root already held six source files. `Api()` and `Site<App>()` are `ApiPart` and `SitePart`, with `HostStages`
  (`UseLouisAgent`) and `HostStageContext`, in `LouisAgent.Api.Hosting`.
- **Both C2 changes of #606's review in one pull request**: every way out of the ACP server's read loop waits for its
  requests, and a JSON line that is no request gets -32600 (FX281).

## Sources

- [Microsoft, .NET generic host](https://learn.microsoft.com/en-us/dotnet/core/extensions/generic-host)
- [Microsoft, IHostApplicationBuilder](https://learn.microsoft.com/en-us/dotnet/api/microsoft.extensions.hosting.ihostapplicationbuilder?view=net-10.0-pp)
- [Microsoft, service registration and the Add{Group} convention](https://learn.microsoft.com/en-us/dotnet/core/extensions/dependency-injection/service-registration)
- [Microsoft, options pattern guidance for library authors](https://learn.microsoft.com/en-us/dotnet/core/extensions/options-library-authors)
- [NuGet, Microsoft.Extensions.Hosting.Abstractions](https://www.nuget.org/packages/microsoft.extensions.hosting.abstractions/)
- [Refactoring.Guru, Builder](https://refactoring.guru/design-patterns/builder), and [Fowler, Fluent Interface](https://martinfowler.com/bliki/FluentInterface.html)

---
[Plans](README.md) · [TODO](../../../TODO.md)
