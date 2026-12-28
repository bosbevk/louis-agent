# Change the API

> **How-to.** Change the HTTP host, `src/hosts/LouisAgent.Api`: add an endpoint, add a session option, change the event
> stream, serve the other web app, and test it. **Elsewhere:** how it works in
> [LouisAgent.Api](../projects/LouisAgent.Api.md); every endpoint and event in
> [How the agents and endpoints talk](../AGENT_COMMUNICATION.md).

![The API at a glance: LouisAgent.Api serves sessions with their streamed answers, the workspace and git routes, the admin routes and a site's pages, all under /v1 behind the key](diagrams/change-the-api.svg)

The API serves sessions over HTTP with their answers streamed as Server-Sent Events, the workspace and git endpoints,
the admin routes, and a site's pages. A program is start-up only. The routes are in `Endpoints/`, and a turn's stream
in `Sessions/`. Behaviour that every host needs belongs in core.

## Run it

```bash
pwsh demos/louis-agent/docker/up.ps1 up -d --build api   # http://127.0.0.1:5082
```

Every route is under `/v1` except `/health` ([ADR 0039](../adr/0039-api-routes-under-v1.md)). Every `/v1` call needs
the API's key, `Api:ApiKey`, as `x-api-key` (or `Authorization: Bearer`) unless the route is marked open. Without a
key, the API refuses to start, unless `Api:Auth` set to `off` says you mean it
([FX18](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/fixes/FX18-auth-fails-closed.md)). Then it answers
only your own machine, so call it on `127.0.0.1` or `localhost`.

A host with accounts needs its key check on, and then each route also says who may call it
([who may call what](../projects/LouisAgent.Api.md#on-a-host-with-accounts-a-route-says-who-may-call-it)).

## Add an endpoint

![Adding an endpoint: the test first, named by the rule, mapped with its concern, protected by the key, then the route golden written again and reviewed](diagrams/change-the-api-flow.svg)

1. **Test first.** A rule the endpoint keeps (a limit, a parse, a refusal) goes in a plain class with NUnit tests in
   `src/tests/hosts/LouisAgent.Api.Tests`, mirroring the folder; what the route answers (its status, its `Location`, its `401`)
   is tested in memory with `ApiTestHost`, as `SessionCreatedTests` does.
2. **Name it by the rule** ([ADR 0039](../adr/0039-api-routes-under-v1.md)): a noun, one plural name for a collection
   and its items (`/v1/git/branches`, `/v1/git/branches/{name}`); a create is a `POST` to the collection that answers
   `201` with `Location` (`Results.Created`, the path built from `ApiMap.Version`); a delete is `DELETE`; an action no
   method names is `POST /v1/{resource}/{verb}`, the verb last.
3. **Put it with its concern.** A new area gets its own `Endpoints/{Area}Endpoints.cs` (or a folder, as `Endpoints/Git/`
   is) with a `Map{Area}` extension on `IEndpointRouteBuilder` (`GitBranchesEndpoints` is the model), called from
   `ApiMap.MapApi` on the `v1` group beside the others, never from `Program.cs`. Its paths leave the version out
   (`"/git/branches"`): the group adds it. Take what it needs from the container as parameters (`AgentEngine`,
   `AgentEngineFactory`, `AgentSessions`).
4. **Protect it.** A route under `/v1` needs the key unless the code marks it otherwise, so a new one is closed until
   you open it. Mark it `.WithAccess(RouteAccess.Open)` only when it holds nothing private, and say why in a comment,
   as the prices and the rates do. The admin endpoints have their own key, on the admin group (`AdminGroup`,
   `RouteAccess.AdminKey`). Map a route with that mark on `MapAdminGroup`, which puts the door there. Without accounts
   such a route mapped anywhere else is a 404. A route only other hosts call, which acts with no chat around it, takes
   `RouteAccess.HostKey`: the key opens it, and a signed-in person never does, as the skills routes are.
   A host with a route of its own (louis-agent.dev keeps its CV) doesn't add it here: its program names it as a part,
   `.Routes(v1 => v1.MapSiteResume(resumes))`, which is handed the API's own `/v1` group in the routes stage, with the
   same key check, so the host's routes are closed until opened, like the framework's own.

   Then say who may call it on a host with accounts, with `.WithCallers(…)` and one or more of `RouteCallers`:
   `Anyone`, `SignedIn`, `Member`, `Operator` or `Key`. A customer's own route is
   `.WithCallers(RouteCallers.Member)`. A route that says nothing answers only the operator, and the start names it in
   the log. `RouteDoorsTests` fails until its table has a new route of the API's own.

   A program outside this repository does the same for each route it maps itself, with
   `using LouisAgent.Abstractions.Tenancy.Routes;` and `using LouisAgent.Api.Endpoints.Routing;`. With accounts on, it
   also needs `Accounts:Operators` for its admin ([the operator](../SETUP.md#the-operator)), its key check on and no
   visitors' door. Whatever it ran with the admin key needs the operator's sign-in instead. Reload any admin tab that was
   open before you turned accounts on.
5. **Regenerate the route golden** (`LOUIS_UPDATE_GOLDEN=1 dotnet test src/tests/hosts/LouisAgent.Api.Tests --filter
   ApiRoutesSnapshotTests`) and review its diff: one line per route, with its method and who may call it.
   `ApiRouteRuleTests` checks the rule on the real table.
6. **Keep the guards.** A path from a client goes through `WorkspaceBoundary`; a git call through
   the endpoint's `GitRunner`, which keeps to the host's limits, with its arguments as a list, never a shell line
   ([ADR 0004](../adr/0004-arguments-as-data.md)), and a read through its `ReadAsync`, so it runs nothing the
   repository names. A `GET` hands its request's `CancellationToken` to each read, so it stops with its client; a
   change hands on none, so a client that leaves never cuts one short; only git's time limit does. Never a process of
   the host's own: `HostProcessStartsTests` fails on one.
7. **Errors and texts.** An error is `ApiErrors.Body(type, message)`, the shape Claude's API uses; every text is a
   member of `Messages/ApiUserText` (what a client sees), `ApiGitText` (what the git tabs see), `ApiApprovalText`
   (what a person approving sees), `ApiLogMessage` (a log line) or `ApiErrorMessage` (an exception's text)
   ([ADR 0009](../adr/0009-message-text-as-enum-templates.md)).
8. **Document it** in [How the agents and endpoints talk](../AGENT_COMMUNICATION.md#the-http-api-louis-agentapi) and the
   API's design doc. A client names the whole route, version included (`"v1/git/branches"`).

## Add a session option

A session's options are fixed when it opens, as its toolsets are, so its prompt stays cacheable
([ADR 0006](../adr/0006-toolsets-per-session.md)).

1. Add the field to `CreateSessionRequest`, the contract the API and its clients share, in
   `src/engine/LouisAgent.SessionStream/Wire/Requests/`. Name it in JSON as the others are (a two-word name takes a
   `JsonPropertyName`, as `time_zone` does). The API reads it in `Sessions/Requests/CreateSessionRequestReading.cs`, with
   a test in `CreateSessionRequestTests` for its parsing and its limits.
2. Validate it before any engine is built, and refuse a bad value with a 400 and its reason, as an unknown role is.
3. Add it to `SessionRequest` in `Sessions/Opening/`, with its default, and set it where `SessionHandlers` builds
   the request. `SessionOpening` reads it in the step it belongs to, or `AgentSession` carries it; a test in
   `AgentSessionsTests` with the fake model client.
4. If it is a choice of a fixed set, it is an enum parsed once with `SettingChoice`
   ([ADR 0024](../adr/0024-choices-are-enums.md)). Add the field to `AgentApi.CreateSessionAsync` in
   `src/web/LouisAgent.Web` if the web apps send it.

The model a session runs on is such an option, sent as two words, `model` and `effort`, and read as one pair
(`TryReadPair`), so a new place that opens a session names a pair, never a profile. Two checks hold who may name a
pair other than the host's default, `ModelGate.CheckAtTheDoor` before a visitor's request is narrowed and
`ModelGate.CheckOpening` once its owner is known; a new way to open a chat goes through both, or the dearer model
becomes free to anyone. The refusals are `ApiUserText.PairUnreadable`, `PairNeedsTheOperator` and `PairNeedsARun`, each
a `400` that names the default pair. A chat keeps the pair it opened on, so a route that brings a stored chat back
answers a chat whose pair the host has dropped as one that isn't there.

## Change the event stream

`Sessions/TurnStream.cs` runs a turn, and `ITurnStreamFormat` (`Sessions/Streaming/`) writes it. Its one format is
`Sessions/Streaming/Claude/ClaudeStreamFormat.cs`, which writes Claude-shaped events: `message_start`;
`content_block_start`, `_delta` and `_stop` for thinking, text, `tool_use` and `tool_result`; `message_delta` with the
turn's usage; and `message_stop`. A client picks the format with `"stream"` on `POST /v1/sessions` (`StreamFormat`,
Claude by default), and the session keeps it. Two kinds of client read the stream: the web (through the
session-stream reader, `LouisAgent.SessionStream`) and the orchestrator.

To add a new event or field to the Claude format, add it without changing an existing one, test it, and regenerate
`src/tests/hosts/LouisAgent.Api.Tests/Sessions/StreamGolden.sse` with `LOUIS_UPDATE_GOLDEN=1 dotnet test src/tests/hosts/LouisAgent.Api.Tests --filter
StreamGoldenTests`. Read the golden's diff before you commit it. A new format is a new `StreamFormat` member and its
`ITurnStreamFormat` writer, tested beside `StreamGoldenTests`. A turn's `message_start` names the model and effort the session
runs on, which the shared reader (`SessionEvents`) carries, so a client that needs the pair reads it from there. Then update the stream's section in
[How the agents and endpoints talk](../AGENT_COMMUNICATION.md#the-event-stream).

## Serve another web app

The API serves whatever web app the program references, and nothing in the API names one, so keep it that way. A
program names the API and its web app as parts, `.Api()` and `.Site<App>(…)`, and `UseLouisAgent()` runs them in
their stages: the key check first, then the app's files, its pages, and the routes. Pages of the site's own, such as
louis-agent.dev's moved addresses, are a `.Pages(…)` part named before the site, so they come before its fallback.

`Site<App>()` takes the web app's assembly from its app's type, the services its pages inject, and the word its
landing's sections sit under, and serves each page as HTML through `MapLouisAgentSite` (F121). A page that declares a
`PageHead` is rendered once per process and served with its own title, description, structured data, canonical link
and words. Any other page gets the plain `index.html`.

## The whole program

This is the API's `Program.cs`, the one the coding agent's API runs (`demos/louis-agent/hosts/LouisAgent.CodingApi`),
complete, so a developer can paste it and change the catalogue and the web app for their own (FX96). The accounts,
the evals and the budgets are optional parts; leave any out and the API runs without it.

```csharp
using LouisAgent.Accounts.Config;
using LouisAgent.Accounts.Hosting;
using LouisAgent.Api.Budgets.Hosting;
using LouisAgent.Api.Evals.Hosting;
using LouisAgent.Api.Hosting;
using LouisAgent.Coding;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Ollama;
using LouisAgent.Core.OpenAi;
using LouisAgent.Core.Telemetry;
using LouisAgent.Core.Web;

// The coding agent's API. It loads what this demo's catalogue names, and serves the code-review app, with the
// framework's accounts when Accounts:SqlUrl is set, its agents' evals, the triage team's among them, and the
// budgets. The parts run in their stages (F140.2): the accounts, so a signed-in person passes in place of the key, then
// the key check, before any file, page or route, since the agent can run shell commands and write files.
var builder = WebApplication.CreateBuilder(args);
builder.AddLouisAgent(agent => agent
    .Anthropic().Ollama().OpenAi()
    .Web().Telemetry()
    .Api().Accounts(AccountsOptions.From(builder.Configuration)).Evals().Budgets()
    // The code-review app: the chat and the admin, none meant for search, so each answers the plain shell.
    .Site<LouisAgent.CodeReview.App>(services =>
    {
        services.AddSingleton(new LouisAgent.Web.Text.ChatText());
        services.AddSingleton(new HttpClient());
    })
    .AddCoding());
var app = builder.Build();
app.UseLouisAgent();
app.Run();
```

It runs with `Api:ApiKey` set (or `Api:Auth` set to `off` for a local try), a model's key
(`Llm:Profiles:anthropic:ApiKey`, or Ollama with none), both in your user secrets, and the paths in the program's
`appsettings.Development.json`; the rest has defaults.

## Test it

```bash
dotnet test src/tests/hosts/LouisAgent.Api.Tests
```

The sessions run against a fake model client that is never called; the benchmark store's contract runs against the
in-memory store, and against MongoDB when `BENCHMARKS_MONGO_URL` is set (CI sets it). The routes run in memory
(`ApiTestHost`): the table is pinned by `ApiRoutesSnapshot.json`, the key gate is tried on every route
(`AgentKeyGateTests`), and the git routes run in a temporary repository (`GitResourceTests`, in
`LouisAgent.Api.IntegrationTests`). A streamed turn needs
the model, so check one by hand, and check a new route on the running stack with and without the key, as it answers
without accounts:

```bash
curl -s -o /dev/null -w "%{http_code}\n" http://127.0.0.1:5082/v1/your-endpoint                     # 401
curl -s -H "x-api-key: $KEY" http://127.0.0.1:5082/v1/your-endpoint                                  # its answer, $KEY your Api:ApiKey
```

## Before you ask for a review

- [ ] Every new route is under `/v1`, named by the rule, and needs the key, or is marked open on purpose and says why.
- [ ] The route golden regenerated and its diff reviewed.
- [ ] Paths through `WorkspaceBoundary`, git arguments as a list.
- [ ] Errors in `ApiErrors`' shape; every text a message enum member.
- [ ] New session options validated before an engine is built.
- [ ] The stream only gained events or fields; the docs say what changed.

---
[Guides](README.md) · [Docs index](../README.md)
