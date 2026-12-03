# Hosts and the API

> **Reference.** Every way the engine is put in front of people and programs: the one builder, the CLI, Rider's ACP
> host, the MCP server, the HTTP API with every route, accounts and stored chats. Each feature, how far it is built,
> and where it lives. **Elsewhere:** how each host works inside in [projects/](../projects/README.md); the builder's
> rule in [ADR 0137](../adr/0137-a-host-composes-through-one-builder.md); the guards on these routes in
> [Safety](safety.md).

![The hosts: one builder composes the engine, and the CLI, Rider, an MCP client and the HTTP API each reach the same agent](diagrams/hosts-and-api.svg)

A host is a program that puts the engine in front of someone. The CLI talks to you in a terminal, and the ACP host
talks to Rider. The MCP server hands the tools to another AI client. The API serves chats over HTTP to a website or
any program. Hosts stay thin: each maps the engine's stream to its protocol and holds no agent behaviour, so the same
agent behaves the same in all of them.

The page starts with the builder every host composes through, then each host. The API's routes follow, group by
group, and last come the stored chats and accounts the API can add. A path is under `src/hosts/` unless it names
another folder.

## The builder

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| One builder | Every host composes with `builder.AddLouisAgent(agent => …)` on .NET's `IHostApplicationBuilder`, and a web host maps its routes with `app.UseLouisAgent()` | Built | `src/engine/LouisAgent.Core/Hosting/Builder/` |
| Parts a host opts into | `.Anthropic()`, `.OpenAi()`, `.Ollama()`, `.Web()`, `.Telemetry()`, `.Api()`, `.Budgets()`, `.Evals()`, `.Accounts()`, `.Acp()`, `.Mcp()`, `.Console()`, `.Approvals()`, `.Discovery()` | Built | each part's own project |
| The catalogue | `.AddIdentity()`, `.AddPack()` and `.AddCatalog()` name what the agent is and can do; only a program's catalogue knows them all | Built | `src/engine/LouisAgent.Core/Hosting/Builder/CatalogEntries.cs`, `src/engine/LouisAgent.Core/Agent/Catalog/` |
| Settings checked at start | Every setting is a key of its section, bound once and checked as the host starts; a bad one stops it and names the key ([ADR 0139](../adr/0139-a-hosts-settings-are-options-appsettings-their-defaults.md)) | Built | `src/engine/LouisAgent.Core/Config/` |
| A pack's settings | A pack asks for its settings by type, and the host binds them from its own configuration | Built | `src/engine/LouisAgent.Core/Hosting/Builder/PackSettings/` |
| A host with no model | `AgentHost.BuildToolHost` builds an engine that only serves tools, as the MCP server does | Built | `src/engine/LouisAgent.Core/Hosting/AgentHost.cs` |
| An agent as one package | An agent ships as one package with one `Add` method a host calls in one line | Built | `src/site/LouisAgent.Agents.*`, `src/tests/packages/LouisAgent.Agents.Sample` |
| Graceful stop | A host stops within `ShutdownTimeout` (30 s), flushing its traces | Built | `src/engine/LouisAgent.Core/Hosting/Builder/` |

## The CLI

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| A chat in the terminal | An interactive chat, or one prompt and its answer for a script | Built | `LouisAgent.Cli/ConsoleChat.cs` |
| What it shows | The answer on stdout; thinking, tool status and the usage line in grey on stderr, so a script reads only the answer | Built | `LouisAgent.Cli/ConsoleChat.cs`, `ConsoleAnswer.cs` |
| Approvals | A call the policy asks about is put to you as a question | Built | `LouisAgent.Cli/ConsoleAsk.cs` |
| Commands | `/skills`, `/approve`, `/reject` and `/usage` | Built | the engine's `Agent/Commands/` |
| Ctrl+C | Stops the answer in progress; with none running it leaves the chat | Built | `LouisAgent.Cli/ConsoleChat.cs` |
| On the agent API | The CLI talks to the API instead of running its own engine | Planned (F47) | |

## Rider, through ACP

The Agent Client Protocol (ACP) is how an editor talks to an agent: JSON-RPC lines over the agent's stdin and stdout.

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Rider's AI chat | Speaks ACP version 1 to Rider, which starts it as a child process | Built | `LouisAgent.Acp/AcpServer.cs`, `Protocol/` |
| Several sessions | Each Rider chat is its own session with its own history, kept in memory until Rider closes the host | Built | `LouisAgent.Acp/Turns/` |
| Streaming | The answer, the thinking and each tool call as a card with its status, as they come | Built | `LouisAgent.Acp/Protocol/Updates/` |
| Permissions | A call the policy asks about becomes Rider's own permission request | Built | `LouisAgent.Acp/Protocol/Permissions/` |
| Cancel | Rider's stop ends the turn | Built | `LouisAgent.Acp/Turns/` |
| Attached files | A file you attach is read from disk and cut at `Acp:Limits`; a file merely open in the editor is left out | Built | `LouisAgent.Acp/Prompting/PromptBuilder.cs` |
| Container paths | A path on your Windows machine is found inside the agent's mounted folders when it runs in Docker | Built | `LouisAgent.Acp/Paths/ContainerPaths.cs` |
| Usage in the chat | A usage line after each answer when `Agent:UsageInChat` is on | Built | `LouisAgent.Acp/Turns/PromptHandler.cs` |
| Rider's own tools | Found from Rider's MCP server and logged; an agent can't call them yet | Partial (F36) | `LouisAgent.Acp/Rider/` |
| Sessions that survive | A session loaded again after the host restarts (`loadSession`) | Planned (F43) | |
| Images in the prompt | Rider's image content blocks | Not offered: the host tells Rider it takes none | `LouisAgent.Acp/Protocol/AcpCapabilities.cs` |

## The MCP server

The Model Context Protocol (MCP) lets another AI client, such as Claude Desktop or an IDE, call tools. The MCP server
hands such a client the agent's raw tools, never a model: the client brings its own
([ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md)).

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Two transports | stdio, for a client that starts it, and streamable HTTP, for one on the network | Built | `LouisAgent.Mcp/Transport/` |
| The engine's tools | Every tool of the catalogue's packs, published with its effect as MCP's read-only, destructive, idempotent and open-world hints | Built | `LouisAgent.Mcp/Tools/EngineToolSync.cs` |
| Kept in step | When the engine's tools change (a skill approved, a reload), the server sends `tools/list_changed` and the client sees it without reconnecting | Built | `LouisAgent.Mcp/Tools/EngineToolSync.cs` |
| The agent's guidance | A read-only tool hands the client's model the guidance the agent itself reads, so it uses the tools the same way | Built | `LouisAgent.Mcp/Tools/SkillsToolProvider.cs` |
| Feeds as resources | Each pack's data feed is a resource at `feeds://{name}`, the same feed the API serves | Built | `LouisAgent.Mcp/Resources/FeedResources.cs` |
| A key over HTTP | Over HTTP every request shows the key; over stdio none is needed | Built | `LouisAgent.Mcp/McpKeyGate.cs` |
| Skills as MCP resources | MCP's own `skill://` resources (SEP-2640) | Planned (F178) | |
| Other MCP servers as packs | An agent calls tools from another MCP server | Planned (F36) | |

## The HTTP API

The API is the framework's main host: chats over HTTP with Server-Sent Events, plus the routes a web app, an
admin and other hosts need. Its routes are versioned under `/v1`, and a test pins the whole list
(`src/tests/hosts/LouisAgent.Api.Tests/Endpoints/Routing/ApiRoutesSnapshot.json`). Each route needs one of four kinds
of access. **Open** is anyone. **Key** is the agent's key, or a chat's secret for its own chat. **Host key** is
another louis-agent host, and **admin** is the admin's key.

### Chats

| Route | Access | What it does |
|---|---|---|
| `POST /v1/sessions` | key | Opens a chat: its identity, toolsets, role, model profile, where the user is and their time zone, usage tags (task, run, service), and a replay for an eval |
| `GET /v1/sessions/{id}` | key | Reads the chat |
| `DELETE /v1/sessions/{id}` | key | Ends it |
| `POST /v1/sessions/{id}/messages` | key | Sends a message with its attachments and the page the visitor reads, and streams the answer back as Server-Sent Events |
| `POST /v1/sessions/{id}/cancel` | key | Stops the running turn |
| `GET /v1/sessions/{id}/work` | key | What the chat's subagents did |
| `GET /v1/sessions/{id}/approvals` | key | The calls waiting for an answer |
| `POST /v1/sessions/{id}/approvals/{requestId}/answer` | key | Answers one, once or for this chat |
| `POST /v1/sessions/{id}/approvals/continue` | key | Carries the turn on once the set is answered |
| `POST /v1/sessions/{id}/skills/{name}/decide` | key | Approves, keeps for this chat or rejects a skill the agent drafted |

A chat answers one message at a time; a second while it is busy is refused. The stream is written in Claude's own
event format: `message_start`, `content_block_start`, `content_block_delta`, `content_block_stop`, `message_delta`
and `message_stop`. Beside them come events of ours: `sub_session`, which nests a subagent's event inside the
parent's, and `approval_request`, `approvals_written_over`, `skill_drafted` and `budget_warning`. A failed turn's
`error` names its kind: `api_error`, `replay_miss_error`, `account_limit_error`, `budget_error` or
`budget_ask_error`. The shared reader is `src/engine/LouisAgent.SessionStream`.

### What the host offers

| Route | Access | What it does |
|---|---|---|
| `GET /health` | open | Whether the host is up |
| `GET /v1/prices` | open | The price table, which other hosts can read their prices from |
| `GET /v1/rates`, `GET /v1/rates/display` | open | Today's exchange rates, and the currency costs are shown in |
| `GET /v1/limits` | open | What a chat may send: the file sizes and the upload size |
| `GET /v1/toolsets`, `/v1/roles`, `/v1/identities`, `/v1/llm-profiles`, `/v1/model` | key | What a chat can be opened with |
| `GET /v1/feeds`, `/v1/feeds/{name}`, `/v1/feeds/{name}/{id}` | open | The packs' data feeds |
| `GET /v1/site/places?q=` | open | Searches a site's places, best first, at most 8 |
| `GET /v1/site/page?address=` | open | A page of the site as the guide's widget would send it |
| `ANY /v1/{**path}` | key | An unknown route, answered as one |

### The workspace and git

These serve a web app that shows the agent's workspace. They use the same boundary and secret-file list as the tools,
and they expose part of git, not every command: nothing here pushes, pulls or rebases.

| Route | Access | What it does |
|---|---|---|
| `GET /v1/workspace/entries`, `GET /v1/workspace/file` | key | Lists the workspace, and reads a file up to 1 MB |
| `GET /v1/git/status`, `GET /v1/git/diff` | key | The changes, and their diff up to 500,000 characters |
| `POST /v1/git/stage`, `/unstage`, `/discard` | key | Stages, unstages or throws away changes |
| `GET /v1/git/commits`, `GET /v1/git/commits/{sha}`, `POST /v1/git/commits` | key | The history, one commit, and a new commit |
| `GET /v1/git/branches`, `GET /v1/git/branches/{name}`, `DELETE /v1/git/branches/{name}` | key | The branches, one branch, and deleting one |
| `POST /v1/git/merge` | key | Merges a branch |

### The skills, owned by the API

| Route | Access | What it does |
|---|---|---|
| `GET /v1/skills` | host key | The approved skills and their version tag |
| `POST /v1/skills/reload`, `POST /v1/skills/seed` | host key | Reads the folder again; brings in the starting skills |
| `GET /v1/skills/drafts`, `POST /v1/skills/drafts`, `GET /v1/skills/drafts/{name}` | host key | The drafts, a new draft checked, and one draft with its hash |
| `POST /v1/skills/drafts/{name}/decide` | host key | A decision bound to the draft's hash |
| `GET /v1/skills/{name}/snapshot` | host key | The skill at the version a hash names |

### The admin

| Route | Access | What it does |
|---|---|---|
| `GET /v1/admin/overview` | admin | Spend today and this month, by part and identity, and the latest talks |
| `POST /v1/admin/sessions/{id}/mine` | admin | Marks a chat the admin opened as theirs, so the overview tells the admin's talks from visitors' |
| `GET /v1/admin/prompts` | admin | Every built-in prompt |
| `GET /v1/admin/screens`, `GET …/screens/{name}/rows`, `GET`/`PUT …/rows/{id}`, `POST …/screens/{name}/actions/{action}` | admin | A pack's screens: its rows searched and paged, one row read or changed, an action run |
| `GET /v1/admin/imports`, `POST …/imports/{name}/preview`, `POST …/imports/{name}/save` | admin | A pack's imports: an upload previewed, then saved, up to 20 MB |

### Budgets and evals, when the host adds them

| Route | Access | What it does |
|---|---|---|
| `GET /v1/sessions/{id}/budget` | key | The chat's budget state |
| `GET /v1/sessions/{id}/budget/ask`, `POST …/budget/ask/go-on` | key | The chat's waiting ask, and going on once the owner agrees |
| `GET /v1/admin/budgets`, `PUT`/`DELETE /v1/admin/budgets/{id}` | admin | The budgets, one saved or removed |
| `GET /v1/admin/budgets/asks`, `POST …/asks/{session}/{budget}/approve` or `/refuse` | admin | The visitors' asks, and the owner's answer |
| `GET /v1/admin/evals` | admin | The host's evals, with what a live run is likely to cost |
| `POST /v1/admin/evals/{name}/runs`, `GET /v1/admin/evals/{name}/runs` | admin | Starts a run, live or replayed, one repeat or three; lists an eval's runs |
| `GET`/`DELETE /v1/admin/evals/runs/{id}`, `POST …/runs/{id}/regrade` | admin | Reads a run, stops it, grades it again |
| `PUT`/`DELETE …/runs/{id}/{conversation}/{repeat}/{turn}/criteria/{criterion}/flip` | admin | A person flips a judge's mark, or takes the flip back |
| `GET …/runs/{id}/{conversation}/as-file` | admin | A conversation of a run written back as an eval file |

### The API's limits

| Setting | Default | What it limits |
|---|---|---|
| `IdleChat` | 4 hours | How long a chat nobody uses stays in memory |
| `AttachmentCharacters` | 100,000 | An attached text |
| `PageCharacters` | 6,000 | The page text a message carries |
| `FileBytes`, `ChatFileBytes` | 10 MB, 20 MB | One photo or PDF, and all of a chat's |
| `UploadBytes` | 20 MB | An admin's upload to a pack |
| `WorkspaceFileBytes`, `DiffCharacters` | 1 MB, 500,000 | What the web app shows of a file and a diff |
| `GitTimeout` | 30 s | One git command |
| `TagLength`, `PlaceResults` | 200, 8 | A usage tag, and a place search's answers |

## Stored chats

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Where chats are kept | `Api:Sessions:Store` is `memory` (the default) or `mongo`, with `Api:Sessions:Url` | Built | `LouisAgent.Api/Config/SessionStoreOptions.cs` |
| Surviving a restart | In MongoDB a chat's opening (`sessions`) and each turn (`turns`) are kept, and a chat is read back after a restart | Built | `LouisAgent.Api/Sessions/Store/Mongo/` |
| Kept for a while | A chat is dropped 30 days after its last message (`Retention`), by a TTL index in MongoDB | Built | `MongoSessionStore.cs` |
| The turn log | A line per finished turn in `turns-YYYY-MM.jsonl`, which the admin's overview reads | Built | `LouisAgent.Api/Sessions/Log/TurnLog.cs` |
| Long chats | A chat too long for the model's window, compacted | Planned (F9) | |

## Accounts

`LouisAgent.Accounts` adds sign-in to a site, on ASP.NET Core Identity with SQL Server through EF Core. Without
`Accounts:SqlUrl` every account call is a quiet no, so a site without accounts still runs.

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Identity's own routes | Register, sign in, confirm an email, resend it, forget and reset a password, under `/account` | Built | `LouisAgent.Accounts/AccountsStartup.cs` |
| The person | `/account/me`, `PUT /account/profile`, `/account/password`, `/account/logout`, and `DELETE /account` to delete it | Built | `LouisAgent.Accounts/Endpoints/AccountRoutes.cs` |
| Sign in elsewhere | Google, Microsoft and LinkedIn (through OpenID Connect), linked and unlinked at `/account/external/{provider}` | Built | `LouisAgent.Accounts/` |
| Passkeys | Add, list and remove passkeys, and sign in with one, under `/account/passkeys` | Built | `LouisAgent.Accounts/Endpoints/AccountRoutes.cs` |
| Two-factor | An authenticator app (TOTP) and recovery codes | Built | `src/web/LouisAgent.Web.Accounts` |
| Tenants | Every account belongs to a tenant, found from the site's host name, so one email can have an account on two sites | Built | `LouisAgent.Accounts/Store/` |
| Migrations | The database is brought up to date as the host starts | Built | `LouisAgent.Accounts/Store/AccountsMigrator.cs` |
| Mail | A sender behind Identity's `IEmailSender`; the one shipped logs the mail instead of sending it | Partial: no real mail sender yet | `LouisAgent.Accounts/Mail/LogEmailSender.cs` |
| Accounts in the agent API | A chat, a budget and a tenant tied to a signed-in person | Planned (F43) | |

## The site's own API

`LouisAgent.SiteApi` is the API program behind louis-agent.dev. It adds two routes of its own beside the framework's:
`GET /v1/site/now`, the /now report read from GitHub and kept 15 minutes (`src/site/LouisAgent.SiteNow`), and
`GET /v1/site/cv`, the CV's data. These belong to the site, not the framework.

---
[Docs index](../README.md) · Related: [the catalogue](README.md), [LouisAgent.Api](../projects/LouisAgent.Api.md),
[LouisAgent.Accounts](../projects/LouisAgent.Accounts.md), [Safety](safety.md)
