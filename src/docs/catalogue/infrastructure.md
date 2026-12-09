# Infrastructure

> **Reference.** What keeps the framework running, measured and shipped: where everything is stored, logs and traces,
> CI and releases, the packages, Docker, Azure, the test helpers, the tools and the site template. Each feature, how
> far it is built, and where it lives. **Elsewhere:** how to debug in [Debug and logs](../guides/debug-and-logs.md);
> how tests run in [Write and run tests](../guides/write-tests.md); the deployment in
> [the deployment view](../architecture/07-deployment-view.md).

![Infrastructure: what the framework writes to disk and to MongoDB, the logs and traces it sends, and how CI, packages, Docker and Azure ship it](diagrams/infrastructure.svg)

An agent framework is more than its engine. Something has to keep the chats and the costs, and show what happened
when a turn went wrong. Something has to prove every change before it lands, and put the framework where people can
use it. This page lists all of that. It starts with what is stored, because that is where you look first when you
want to know what an agent did.

## Where everything is stored

| What | Where | Status | Written by |
|---|---|---|---|
| The usage ledger | `usage-YYYY-MM.jsonl` in the host's log folder (`Agent:LogDirectory`), one line per model request | Built | `src/engine/LouisAgent.Core/Usage/Sinks/JsonlUsageSink.cs` |
| The turn log | `turns-YYYY-MM.jsonl` in the log folder, one line per finished turn | Built | `src/hosts/LouisAgent.Api/Sessions/Log/TurnLog.cs` |
| Oversized results and cut-off calls | `oversized-tool-results.jsonl` and `truncated-tool-calls.jsonl` in the log folder | Built | `src/engine/LouisAgent.Core/Logging/AgentLogging.cs` |
| The host's log | A log file per run of a host, `agent-{host}-{time}-{process}.log`, in the log folder | Built | `src/engine/LouisAgent.Core/Logging/AgentLogging.cs` |
| Chats | MongoDB's `sessions` and `turns` collections, or memory | Built | `src/hosts/LouisAgent.Api/Sessions/Store/` |
| Budgets and asks | MongoDB's `budgets` and `budget_asks` collections, or memory | Built | `src/hosts/LouisAgent.Api.Budgets/Store/`, `Asks/` |
| Accounts | SQL Server, through EF Core | Built | `src/hosts/LouisAgent.Accounts/Store/` |
| Skills | The skills folder (`Agent:SkillsDirectory`), started from a seed folder (`Agent:SkillsSeedDirectory`); only the API opens it | Built | `src/engine/LouisAgent.Core/Prompting/` |
| Eval runs | One JSON file a run, under the data folder's `evals/runs` | Built | `src/evals/LouisAgent.Evals/Runs/Store/RunStore.cs` |
| Recordings for replay | The web and model answers of eval runs, each kept once by its hash, in the git-ignored data folder | Built | `src/engine/LouisAgent.Core/Sessions/Replay/Store/ReplayStore.cs` |
| The triage team's state | The errors handled so far, in `processed.txt`, beside the run's files | Built | `packs/tools/LouisAgent.Packs.Triage/Feed/JsonLinesErrorFeed.cs` |
| A visitor's chats | The browser's `localStorage` | Built | `src/web/LouisAgent.Web/Storage/ChatStore.cs` |
| Knowledge and retrieval | A store an agent searches for what it knows | Planned (F45) | |

## Logs and traces

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Logs through `ILogger` | Every log goes through `ILogger` and Serilog to stderr and a file, since stdout is a protocol for the ACP and MCP servers | Built | `src/engine/LouisAgent.Core/Logging/` |
| Messages as templates | Every log line, error, tool result and user text is a message enum member with a template and named holes, never text inline ([ADR 0009](../adr/0009-message-text-as-enum-templates.md)) | Built | each project's `Messages/` |
| Content kept out | By default a log records a keyed hash and the length of each value, never the value; a tool call's line names only the arguments its tool declares, folds the rest into one count and hash, stops at 2,000 characters, and no value the model sends can make it throw; `full` is for a developer's own machine | Built | `src/engine/LouisAgent.Abstractions/Logging/Content/LogContentMode.cs` |
| Traces to a collector | With `OTEL_EXPORTER_OTLP_ENDPOINT` set, every model request and tool call, every request served and sent, and each turn's own span go to an OpenTelemetry collector; with none set, nothing listens | Built | `src/engine/LouisAgent.Core.Telemetry/OtlpTelemetry.cs`, `src/engine/LouisAgent.Core/Telemetry/TurnSpans.cs` |
| Nothing lost at exit | The last spans go out at exit, waiting `TelemetryFlushWait` (3 s) at most, and a crash is logged once first | Built | `src/engine/LouisAgent.Core/Telemetry/LastChance.cs` |
| A dashboard | The Aspire dashboard as a collector, in its own compose file | Built | `demos/louis-agent/docker/docker-compose.observability.yml` |
| Metrics | Counters and timings beside the traces | Planned (F44) | |

## CI and releases

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Checks on a pull request | Builds, runs the unit tests, then the integration tests with `INTEGRATION_REQUIRED=1`, on Ubuntu; checks the ACP host stops cleanly on Windows; builds and lints the Bicep | Built | `.github/workflows/ci.yml` |
| Rule tests | Tests that hold the rules of the code: file and folder sizes, names, layers, references, docs, golden files | Built | `src/tests/engine/LouisAgent.Core.Tests/` and each project's tests |
| The sites deployed | A push to `main` deploys louis-agent.dev and framework.louis-agent.dev to Azure Container Apps, signed in with OIDC | Built | `.github/workflows/deploy-sites.yml` |
| Packages published | A tag `LouisAgent.{Name}-{version}` on `main` publishes that one package to GitHub Packages, with a guard ([ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md)) | Built | `.github/workflows/publish-packages.yml` |
| Proved from outside | A project outside the repository restores the engine and the test helpers from GitHub Packages and runs an agent, by hand or when the workflow itself changes | Built | `.github/workflows/consume-packages.yml` |

## Packages

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| 28 packages | A project is a package only by saying `IsPackable`: the engine and its libraries, the contracts, the API and accounts, the web and accounts' web, the diagrams, six general packs, the session stream, the sample agent and the two test helpers | Built | `Directory.Build.props`, `Directory.Build.targets` |
| One version per package | MinVer reads each package's own tags | Built | `Directory.Build.targets` |
| A package carries what it needs | A web package brings its Sass and run-time files, so a product outside this repository builds | Built | `Directory.Build.targets` |
| Hardened for release | The packages ready for the engine's release, and a repository of their own | Planned (F74) | |

Here are the 28 packages one by one, so you can find the one a product needs. A product starts with
`LouisAgent.Core` and adds a provider; everything else is added as the product needs it.

| Package | What it holds | Where it lives |
|---|---|---|
| `LouisAgent.Core` | The engine: the loop, delegation, web access and its guards, skills, usage and the builder | `src/engine/` |
| `LouisAgent.Abstractions` | The contracts everything agrees on: a pack, a tool's effect, messages, the approval policy | `src/engine/` |
| `LouisAgent.Choices` | The one parser for a setting's choices, `SettingChoice.TryParse`, and `.Wire()` | `src/engine/` |
| `LouisAgent.Core.Anthropic` | Claude, through Anthropic's own SDK | `src/engine/` |
| `LouisAgent.Core.OpenAi` | OpenAI and any server that speaks its API | `src/engine/` |
| `LouisAgent.Core.Ollama` | A local model through Ollama | `src/engine/` |
| `LouisAgent.Core.Web` | The browser, search, `robots.txt`, rendering a page, and the recorders | `src/engine/` |
| `LouisAgent.Core.Web.Abstractions` | The web's texts, choices and page readers a pack may share | `src/engine/` |
| `LouisAgent.Core.Telemetry` | The tracer and the collector's sink | `src/engine/` |
| `LouisAgent.SessionStream` | The reader of a chat's event stream, for a client in .NET | `src/engine/` |
| `LouisAgent.Api` | The HTTP API: chats, the admin, the skills, the site's pages | `src/hosts/` |
| `LouisAgent.Api.Contracts` | The API's records and the options its JSON is written with | `src/hosts/` |
| `LouisAgent.Accounts` | Accounts on ASP.NET Identity and SQL Server | `src/hosts/` |
| `LouisAgent.Accounts.Contracts` | The accounts' records, for the account pages to read | `src/hosts/` |
| `LouisAgent.Accounts.Hosting` | The accounts as a part of a web host, with their routes under `/account` | `src/hosts/` |
| `LouisAgent.Web` | The framework's web: the chat, the controls and the frames | `src/web/` |
| `LouisAgent.Web.Accounts` | The account pages | `src/web/` |
| `LouisAgent.Diagrams` | What a diagram drawn from data is: its kinds, records and reader | `src/web/` |
| `LouisAgent.Diagrams.Engine` | What draws one: the layouts and drawings | `src/web/` |
| `LouisAgent.Packs.Files` | The Files pack | `packs/tools/` |
| `LouisAgent.Packs.Git` | The Git pack | `packs/tools/` |
| `LouisAgent.Packs.DotNet` | The .NET pack | `packs/tools/` |
| `LouisAgent.Packs.Shell` | The Shell pack | `packs/tools/` |
| `LouisAgent.Packs.Web` | The Web pack | `packs/tools/` |
| `LouisAgent.Packs.Calculator` | The Calculator pack | `packs/tools/` |
| `LouisAgent.Agents.Sample` | The smallest agent as one package with one `Add` method, to copy | `src/tests/packages/` |
| `LouisAgent.Testing` | The shared fakes and `TestPaths`, for a product's own tests | `src/tests/shared/` |
| `LouisAgent.Web.Testing` | What a site's component tests need | `src/tests/web/` |

## Docker and Azure

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| The demo's stack | The MCP server, the ACP server, the API, a local agent, and Ollama for CPU, NVIDIA or AMD | Built | `demos/louis-agent/docker/docker-compose.yml` |
| The sites' stack | The site, MongoDB 7.0 for chats, and the framework's site | Built | `src/site/docker/docker-compose.yml` |
| Settings by environment | Each program's `appsettings.json` names every setting at its default, an environment's file only what it changes; secrets come from user secrets or a secrets file, never the repository | Built | each program's `appsettings*.json` |
| Azure as one Bicep file | Log Analytics, Application Insights, the Container Apps environment, a registry, a managed identity, Key Vault, storage, and a MongoDB-compatible cluster for chats, on Microsoft's verified modules, pinned; a person deploys it ([ADR 0131](../adr/0131-the-sites-azure-is-one-bicep-file-a-person-deploys.md)) | Built | `src/site/deploy/azure/main.bicep` |
| Hosting for public traffic | Scale, rate limits and the rest a busy public site needs | Planned (F51) | |

## Testing

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Shared fakes | `FakeChatClient` plays the model, `StubHandler` answers HTTP, and fakes stand in for a pack, a feed, a screen and an import, so every unit test runs offline | Built | `src/tests/shared/LouisAgent.Testing` |
| Web test helpers | What a site's component tests need | Built | `src/tests/web/LouisAgent.Web.Testing` |
| Golden files | What the model reads and a component's markup are pinned to files; a deliberate change regenerates them with `LOUIS_UPDATE_GOLDEN=1` | Built | each project's tests |
| Evals replayed in tests | A site's eval played back from git for free | Built | `src/tests/hosts/LouisAgent.Api.Evals.Testing/EvalReplay.cs` |
| Mutation testing | Stryker.NET over the tests | Planned (CL21) | |

## Tools and the template

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| The usage probe | Reads a provider's raw usage and the ledger's prices and totals, and finds cache gaps | Built | `src/tools/LouisAgent.UsageProbe` |
| The docs' diagrams | Draws every picture in the docs from its JSON, and checks none is stale | Built | `src/tools/LouisAgent.DocDiagrams` |
| Films to WebP | Turns the site's recorded films into WebP | Built | `src/tools/LouisAgent.FilmExport` |
| A site from a template | `dotnet new louis-site` makes the smallest site and its API program | Built | `demos/starter/web/LouisAgent.Starter/.template.config/template.json` |

---
[Docs index](../README.md) · Related: [the catalogue](README.md), [Debug and logs](../guides/debug-and-logs.md),
[Write and run tests](../guides/write-tests.md), [the deployment view](../architecture/07-deployment-view.md)
