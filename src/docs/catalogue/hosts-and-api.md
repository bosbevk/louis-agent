# Hosts and the API

> **Reference.** Every way the engine is put in front of people and programs: the one builder, the CLI, Rider's ACP
> host, the MCP server, the HTTP API with every route, accounts and stored chats. Each capability and where its code lives,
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

| Feature | What it does | Where it lives |
| --- | --- | --- |
| One builder | Every host composes with `builder.AddLouisAgent(agent => …)` on .NET's `IHostApplicationBuilder`, and a web host maps its routes with `app.UseLouisAgent()` | `src/engine/LouisAgent.Core/Hosting/Builder/` |
| Parts a host opts into | `.Anthropic()`, `.OpenAi()`, `.Ollama()`, `.Web()`, `.Telemetry()`, `.MongoAudit()`, `.AddMcpServers()`, `.Api()`, `.Budgets()`, `.Evals()`, `.Accounts()`, `.Acp()`, `.Mcp()`, `.Console()`, `.Approvals()`, `.Discovery()` | each part's own project |
| The catalogue | `.AddIdentity()`, `.AddPack()` and `.AddCatalog()` name what the agent is and can do; only a program's catalogue knows them all | `src/engine/LouisAgent.Core/Hosting/Builder/CatalogEntries.cs`, `src/engine/LouisAgent.Core/Agent/Catalog/` |
| Settings checked at start | Every setting is a key of its section, bound once and checked as the host starts; a bad one stops it and names the key ([ADR 0139](../adr/0139-a-hosts-settings-are-options-appsettings-their-defaults.md)) | `src/engine/LouisAgent.Core/Config/` |
| A pack's settings | A pack asks for its settings by type, and the host binds them from its own configuration | `src/engine/LouisAgent.Core/Hosting/Builder/PackSettings/` |
| A host with no model | `AgentHost.BuildToolHost` builds an engine that only serves tools, as the MCP server does | `src/engine/LouisAgent.Core/Hosting/AgentHost.cs` |
| An agent as one package | An agent ships as one package with one `Add` method a host calls in one line | `src/site/LouisAgent.Agents.*`, `src/tests/packages/LouisAgent.Agents.Sample` |
| Graceful stop | A host stops within `ShutdownTimeout` (30 s), flushing its traces | `src/engine/LouisAgent.Core/Hosting/Builder/` |

## Another server's tools

An agent can use the tools of other MCP servers, on any host whose program says `.AddMcpServers()`. The guards on it are
in [Safety](safety.md), and the steps in [Use a server's tools](../guides/use-a-servers-tools.md).

| Feature | What it does | Where it lives |
| --- | --- | --- |
| A server as a toolset | Each server the settings name is a toolset under its name, its tools named for it, as `gate_look` | `src/engine/LouisAgent.Core.Mcp/McpServersPack.cs`, `src/engine/LouisAgent.Core.Mcp/ServerToolName.cs` |
| Asked at the start, and again | Every server is asked as the host starts, a silent one every 30 seconds after and an answering one every 5 minutes; a late one joins the next chat the API opens | `src/engine/LouisAgent.Core.Mcp/Listing/ServerWatch.cs` |
| Why a server is off | `GET /v1/toolsets` gives each server's state in a sentence: no answer yet, silent since when, a hash to copy, a pin to copy or a tool that is missing | `src/engine/LouisAgent.Core.Mcp/Listing/ServerSlot.cs` |
| A guide of your own | A server may name a built-in skill that tells the agent how to use its tools; one that isn't there stops the start | `src/engine/LouisAgent.Core.Mcp/Config/` |
| A server known by its pin | `Pins` in a server's settings, each the SHA-256 of a public key, make that key the only one trusted, checked on every new connection; a key not approved leaves the server off, and the log and `GET /v1/toolsets` give the pin it showed and the setting to write it in | `src/engine/LouisAgent.Core.Mcp/Connecting/Checks/CertificatePinCheck.cs`, `src/engine/LouisAgent.Core.Mcp/Config/Credentials/ServerPinChecks.cs` |
| A product's token | With `CarriesToken`, every request to that server carries the token the product's `IServerTokens`, registered in the host's `Services`, hands over each time, over https only; a refused token ends the call as not run, never sent again, and the product is told | `src/engine/LouisAgent.Core.Mcp/Credentials/IServerTokens.cs`, `src/engine/LouisAgent.Core.Mcp/Connecting/Checks/ServerTokenHandler.cs`, `src/engine/LouisAgent.Core.Mcp/Config/Credentials/ServerTokenChecks.cs` |
| Answers as text | Text, links and structured values reach the model; a picture, a sound or a file is said to be left out, unless the server reads links | `src/engine/LouisAgent.Core.Mcp/Tools/ServerToolAnswer.cs` |
| A server's links read | With `ReadsLinks`, a link reaches the model as a handle of its chat and never its address, and `{server}_read_link` reads it from that server with `resources/read`, sent once: a text framed, a picture or a PDF kept as the chat's file for a pack's tool, a picture inside an answer too | `src/engine/LouisAgent.Core.Mcp/Links/`, `src/engine/LouisAgent.Core.Mcp/Links/AnswerFiles.cs` |

## The CLI

| Feature | What it does | Where it lives |
| --- | --- | --- |
| A chat in the terminal | An interactive chat, or one prompt and its answer for a script | `LouisAgent.Cli/ConsoleChat.cs` |
| In a program of your own | The chat is a package, `LouisAgent.Cli`: a program names its parts on the builder and runs its host with `RunCliAsync` ([how](../guides/change-the-cli.md#use-the-chat-in-your-own-program)) | `LouisAgent.Cli/CliHost.cs` |
| Named toolsets | A program can name the toolsets its chat has, and the model is offered only those, the clock, and `ReadSkill` when the identity has skills to read on demand; an empty list is no toolset, and one the host doesn't know or can't use throws a `ToolsetException` before anything reaches a model. With none named, the chat has every toolset the host can load | `LouisAgent.Cli/CliHost.cs` |
| An opening | What a program says before the first question, printed once after the start's log, the card, the help line and the look's table, or on stderr for a single prompt; its line breaks stay, and any other character that doesn't show is written as its code | `LouisAgent.Cli/Screens/Plain/PlainOpening.cs`, `LouisAgent.Abstractions/Messages/VisibleText.cs` |
| A look | What a program with named toolsets gives its chat to open with: its name, version, purpose and web address, and a table with a row for each part, a word for how it is doing and a note. In colour those words stand on a card beside louis-agent's mark, with a row for the version of louis-agent it runs on, and a narrow window drops the mark first, then an address. `Good`, `Warning` or `Bad` colours only the table's word. The plain chat writes the name as `=== name ===` and the same words under it. Every text shows as written, each character that doesn't show as its code. With no name the chat opens as `louis-agent`, and a single prompt shows none of it ([how](../guides/change-the-cli.md#open-under-your-programs-name)) | `LouisAgent.Cli/Looks/`, `Screens/Rich/Boxes/WelcomeCard.cs`, `Screens/Rich/Boxes/StatusTable.cs`, `Screens/Rich/Brand/`, `Screens/Plain/PlainScreen.cs`, `Screens/Plain/PlainTable.cs` |
| What it shows | The answer on stdout, with the thinking and the tool status as they come, quieter than the answer, each character in them that would drive the terminal written as its code. The usage line goes to stderr in the plain chat and for a single prompt, and stands on the screen in the colour chat. Each result reads `done`, `failed`, `refused`, `not run` or `may have run`, by what the chat itself knows, never by the tool's words; `done` means only that an answer came. After `done` or `failed` comes one line of the tool's answer, with text from outside, such as another server's, after the label `outside text:`. Several calls open together each name their call | `LouisAgent.Cli/Replies/TurnPrinter.cs`, `Replies/CallStates.cs`, `Screens/Plain/PlainScreen.cs`, `Screens/Rich/RichScreen.cs`, `Text/PlainTextWriter.cs`, `Text/ShownAnswer.cs` |
| In colour | A chat on a terminal that shows colour, typed at a keyboard, with `NO_COLOR` not set, is drawn in colour. A file, a pipe, a single prompt and `NO_COLOR` get the plain chat; `NO_COLOR` takes its grey too. In colour, `Assistant` stands on a row of its own, and in a reply that thinks, `Thinking` and `Answer` stand above what they name. A call that waits for you stands in a box with yellow edges; the call itself and what you type have no colour. After 300 milliseconds of waiting, a small sign turns on the next free row and says `Thinking`, `Running` and the tool's name, or how many tools run; its row is blank again before anything else is shown, and a log line stands above it. The opening's mark and louis-agent's row of its card are violet and white where the terminal shows 24-bit colour, else the mark is in one ink and the row reversed. A Windows console's output is UTF-8 while the chat is open, so it can write every letter. When stderr is the terminal too, core's log lines wait while a row is open: in the middle of a reply's row, at a question, and at `You:`. A program that adds `ChatLines()` to its host has the chat read the keys itself, so there a line shows above a half-typed one instead of waiting at `You:`. They come out when the row is free, whole, with each further row six spaces in, and any character that would drive the terminal written as its code. At most 100,000 characters wait; past that the oldest whole messages are left out and a line counts them. A program with `ChatLines()` can also show a line of its own in the open chat with `ChatLines.TryShow`, which is held while a question waits, at most 10,000 characters of them, and give it another text with `ChatLine.TryReplace` for as long as it waits. With `ChatLines.TrySetBottomLine` it keeps one short line, such as what the chat has cost, on a row of its own under the line being typed and under the sign; the line is gone while a reply comes in, a new one waits while a question does, and one too wide for the window is left out. Stderr that goes to a file or a pipe is left alone. The terminal is put back as it was when the chat ends | `LouisAgent.Cli/Screens/ChatScreens.cs`, `Screens/TerminalFacts.cs`, `Screens/Rich/RichScreen.cs`, `Screens/Rich/RichConsole.cs`, `Screens/Rich/Output/TerminalOutput.cs`, `Screens/Rich/Live/WaitingLine.cs`, `Screens/Rich/Live/ScreenLog.cs`, `Lines/HeldMessages.cs`, `Lines/ChatLines.cs`, `Screens/Rich/TerminalSettings.cs` |
| Approvals | A call the policy asks about is put to you whole: every value as JSON, however long, and each character that doesn't show as its code. You answer `y`, `a` for this chat, or `n`. A call asked about every time offers `y` and `n` alone, and an `a` typed there is a no. In colour the call stands in a box, never cut, and the answer line under it repeats the tool's name. There, keys you typed before the question stood on the screen are thrown away, Enter too; in the plain chat an early `y` can still answer. With no question, what you type ahead goes to the next `You:`. Every question is asked before any answer is kept, so after a stop, or when the input ends, no call of that set runs, then or with your next message ([`AP16`](safety.md#approvals)). A call you said no to reads `refused`. After a stop, your next message brings the set's calls back as `not run`, or `may have run` where the chat can't be sure | `LouisAgent.Cli/ConsoleAsk.cs`, `Text/WholeCallText.cs`, `ConsoleAnswer.cs`, `Replies/CallStates.cs`, `Screens/Rich/Boxes/QuestionBox.cs`, `Screens/Rich/Typing/EarlyKeys.cs` |
| Commands | `/help`, which lists them, `/tools`, which lists the agent's tools and which of them wait for your yes, `/skills`, `/approve`, `/reject` and `/usage`; a mistyped one is answered with the command it looks like. In the terminal `/help` also says how to leave | the engine's `Agent/Commands/` |
| Ctrl+C | Stops the answer in progress, at a question about a call too; with none running it leaves the chat, putting the terminal back first. A call still open when the answer stops reads `may have run`, so you check before you repeat it | `LouisAgent.Cli/ConsoleChat.cs`, `Replies/CallStates.cs` |

## Rider, through ACP

The Agent Client Protocol (ACP) is how an editor talks to an agent: JSON-RPC lines over the agent's stdin and stdout.

| Feature | What it does | Where it lives |
| --- | --- | --- |
| Rider's AI chat | Speaks ACP version 1 to Rider, which starts it as a child process | `LouisAgent.Acp/AcpServer.cs`, `Protocol/` |
| Several sessions | Each Rider chat is its own session with its own history, kept in memory until Rider closes the host | `LouisAgent.Acp/Turns/` |
| Streaming | The answer, the thinking and each tool call as a card with its status, as they come | `LouisAgent.Acp/Protocol/Updates/` |
| Permissions | A call the policy asks about becomes Rider's own permission request | `LouisAgent.Acp/Protocol/Permissions/` |
| Cancel | Rider's stop ends the turn | `LouisAgent.Acp/Turns/` |
| Attached files | A file you attach is read from disk and cut at `Acp:Limits`; a file merely open in the editor is left out | `LouisAgent.Acp/Prompting/PromptBuilder.cs` |
| Container paths | A path on your Windows machine is found inside the agent's mounted folders when it runs in Docker | `LouisAgent.Acp/Paths/ContainerPaths.cs` |
| Usage in the chat | A usage line after each answer when `Agent:UsageInChat` is on | `LouisAgent.Acp/Turns/PromptHandler.cs` |
| Rider's own tools | Found from Rider's MCP server and logged; an agent can't call them yet | `LouisAgent.Acp/Rider/` |
| Images in the prompt | Rider's image content blocks | `LouisAgent.Acp/Protocol/AcpCapabilities.cs` |

## The MCP server

The Model Context Protocol (MCP) lets another AI client, such as Claude Desktop or an IDE, call tools. The MCP server
hands such a client the agent's raw tools, never a model: the client brings its own
([ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md)).

| Feature | What it does | Where it lives |
| --- | --- | --- |
| Two transports | stdio, for a client that starts it, and streamable HTTP, for one on the network | `LouisAgent.Mcp/Transport/` |
| The engine's tools | Every tool of the catalogue's packs, published with its effect as MCP's read-only, destructive, idempotent and open-world hints | `LouisAgent.Mcp/Tools/EngineToolSync.cs` |
| Kept in step | When the engine's tools change (a skill approved, a reload), the server sends `tools/list_changed` and the client sees it without reconnecting | `LouisAgent.Mcp/Tools/EngineToolSync.cs` |
| The agent's guidance | A read-only tool hands the client's model the guidance the agent itself reads, so it uses the tools the same way | `LouisAgent.Mcp/Tools/SkillsToolProvider.cs` |
| Feeds as resources | Each pack's data feed is a resource at `feeds://{name}`, the same feed the API serves | `LouisAgent.Mcp/Resources/FeedResources.cs` |
| A key over HTTP | Over HTTP every request shows the key; over stdio none is needed | `LouisAgent.Mcp/McpKeyGate.cs` |
| No other site's page | Over HTTP a request a browser sends from another site's web page is refused, key or not | `LouisAgent.Mcp/McpOriginGate.cs` |

## The HTTP API

The API is the framework's main host: chats over HTTP with Server-Sent Events, plus the routes a web app, an
admin and other hosts need. Its routes are versioned under `/v1`, and a test pins the whole list
(`src/tests/hosts/LouisAgent.Api.Tests/Endpoints/Routing/ApiRoutesSnapshot.json`). Each route needs one of four kinds
of access. **Open** is anyone. **Key** is the agent's key, or a chat's secret for its own chat. **Host key** is
another louis-agent host, and **admin** is the admin's key.

That table of access is for a host without accounts. On a host with them, a route also says who may call it, and one
that says nothing answers only the operator ([who may call what](../projects/LouisAgent.Api.md#on-a-host-with-accounts-a-route-says-who-may-call-it)).
The chats are a tenant member's or another program's with the key. The workspace, git, the model profiles, the
decision on a drafted skill and every **admin** route are the operator's, a named person signed in with a second step,
and no key opens the admin. `GET /v1/identities` gives the operator each identity's voice and packs, and another program
with the key the names alone.

### Chats

| Route | Access | What it does |
|---|---|---|
| `POST /v1/sessions` | key | Opens a chat: its identity, toolsets, role, the model and effort it runs on (a pair other than the host's own only for the operator's chat), where the user is and their time zone, usage tags (task, run, service), and a replay for an eval |
| `GET /v1/sessions/{id}` | key | Reads the chat |
| `DELETE /v1/sessions/{id}` | key | Ends it |
| `DELETE /v1/sessions/operations/{operation:guid}` | host key | Cancels a peer create by operation ID, even before it has returned a session ID |
| `POST /v1/sessions/{id}/messages` | key | Sends a message with its attachments and the page the visitor reads, and streams the answer back as Server-Sent Events. A visitor's chat takes a set number of messages, each of a set length |
| `POST /v1/sessions/{id}/cancel` | key | Stops the running turn |
| `GET /v1/sessions/{id}/work` | key | What the chat's subagents did |
| `GET /v1/sessions/{id}/approvals` | key | The calls waiting for an answer |
| `POST /v1/sessions/{id}/approvals/{requestId}/answer` | key | Answers one: once, for this chat, or no. A call asked about every time takes no answer for the chat |
| `POST /v1/sessions/{id}/approvals/continue` | key | Carries the turn on once the set is answered |
| `POST /v1/sessions/{id}/skills/{name}/decide` | key | Approves, keeps for this chat or rejects a skill the agent drafted |

A chat answers one message at a time; a second while it is busy is refused. The stream is written in Claude's own
event format: `message_start`, `content_block_start`, `content_block_delta`, `content_block_stop`, `message_delta`
and `message_stop`. Beside them come events of ours: `sub_session`, which nests a subagent's event inside the
parent's, and `approval_request`, `approvals_written_over`, `skill_drafted` and `budget_warning`. A failed turn's
`error` names its kind: `api_error`, `replay_miss_error`, `account_limit_error`, `budget_error`,
`budget_ask_error` or `ending_missing_error`. The shared reader is `src/engine/LouisAgent.SessionStream`.

### What the host offers

| Route | Access | What it does |
|---|---|---|
| `GET /health` | open | Whether the host is up |
| `GET /v1/prices` | open | The price table, which other hosts can read their prices from |
| `GET /v1/rates` | open | Today's exchange rates |
| `GET /v1/rates/display` | open | The currency costs are shown in |
| `GET /v1/limits` | open | What a chat may send: the file sizes and the upload size |
| `GET /v1/toolsets` | key | The toolsets a chat can be opened with |
| `GET /v1/roles` | key | The roles a chat can be opened with |
| `GET /v1/identities` | key | The identities a chat can be opened with |
| `GET /v1/llm-profiles` | key | The model and effort pairs a chat can be opened on, the host's own marked |
| `GET /v1/model` | key | The model the host runs itself |
| `GET /v1/feeds` | open | The packs' data feeds |
| `GET /v1/feeds/{name}` | open | One feed's items |
| `GET /v1/feeds/{name}/{id}` | open | One item of a feed |
| `GET /v1/site/places` | open | Searches a site's places (`?q=`), best first, at most 8 |
| `GET /v1/site/page` | open | A page of the site (`?address=`) as the guide's widget would send it |
| `ANY /v1/{**path}` | key | An unknown route, answered as one |

### The workspace and git

These serve a web app that shows the agent's workspace. They use the same boundary and secret-file list as the tools,
so a diff lists a secret file and doesn't show what's in it. They expose part of git, not every command: nothing here
pushes, pulls or rebases.

| Route | Access | What it does |
|---|---|---|
| `GET /v1/workspace/entries` | key | Lists the workspace |
| `GET /v1/workspace/file` | key | Reads a file, up to 1 MB |
| `GET /v1/git/status` | key | The changes |
| `GET /v1/git/diff` | key | Their diff, up to 500,000 characters |
| `POST /v1/git/stage` | key | Stages changes |
| `POST /v1/git/unstage` | key | Unstages them |
| `POST /v1/git/discard` | key | Throws changes away |
| `GET /v1/git/commits` | key | The history |
| `GET /v1/git/commits/{sha}` | key | One commit |
| `POST /v1/git/commits` | key | A new commit |
| `GET /v1/git/branches` | key | The branches |
| `GET /v1/git/branches/{**name}` | key | One branch, its name allowed to hold slashes |
| `DELETE /v1/git/branches/{**name}` | key | Deletes one |
| `POST /v1/git/merge` | key | Merges a branch |

### The skills, owned by the API

| Route | Access | What it does |
|---|---|---|
| `GET /v1/skills` | host key | The approved skills and their version tag |
| `POST /v1/skills/reload` | host key | Reads the folder again |
| `POST /v1/skills/seed` | host key | Brings in the starting skills |
| `GET /v1/skills/drafts` | host key | The drafts |
| `POST /v1/skills/drafts` | host key | A new draft, checked |
| `GET /v1/skills/drafts/{name}` | host key | One draft, with its hash |
| `POST /v1/skills/drafts/{name}/decide` | host key | A decision bound to the draft's hash |
| `GET /v1/skills/{name}/snapshot` | host key | The skill at the version a hash names |

### The admin

| Route | Access | What it does |
|---|---|---|
| `GET /v1/admin/overview` | admin | Spend today and this month, by part and identity, and the latest talks |
| `POST /v1/admin/sessions/{id}/mine` | admin | Marks a chat the admin opened as theirs, so the overview tells the admin's talks from visitors' |
| `GET /v1/admin/prompts` | admin | Every built-in prompt |
| `GET /v1/admin/screens` | admin | The packs' screens |
| `GET /v1/admin/screens/{name}/rows` | admin | A screen's rows, searched and paged |
| `GET /v1/admin/screens/{name}/rows/{id}` | admin | One row |
| `PUT /v1/admin/screens/{name}/rows/{id}` | admin | One row changed |
| `POST /v1/admin/screens/{name}/actions/{action}` | admin | An action of the screen run |
| `GET /v1/admin/imports` | admin | The packs' imports |
| `POST /v1/admin/imports/{name}/preview` | admin | An upload previewed, up to 20 MB |
| `POST /v1/admin/imports/{name}/save` | admin | The upload saved |

### Budgets and evals, when the host adds them

| Route | Access | What it does |
|---|---|---|
| `GET /v1/sessions/{id}/budget` | key | The chat's budget state |
| `GET /v1/sessions/{id}/budget/ask` | key | The chat's waiting ask |
| `POST /v1/sessions/{id}/budget/ask/go-on` | key | Goes on once the owner agrees |
| `GET /v1/admin/budgets` | admin | The budgets |
| `PUT /v1/admin/budgets/{id}` | admin | One budget saved |
| `DELETE /v1/admin/budgets/{id}` | admin | One budget removed |
| `GET /v1/admin/budgets/asks` | admin | The visitors' waiting asks |
| `POST /v1/admin/budgets/asks/{session}/{budget}/approve` | admin | The owner agrees to one |
| `POST /v1/admin/budgets/asks/{session}/{budget}/refuse` | admin | The owner refuses it |
| `GET /v1/admin/evals` | admin | The host's evals, with what a live run is likely to cost |
| `POST /v1/admin/evals/{name}/runs` | admin | Starts a run, live or replayed, one repeat or three, on the model and effort it names or the host's own |
| `GET /v1/admin/evals/{name}/runs` | admin | An eval's runs |
| `GET /v1/admin/evals/runs/{id}` | admin | Reads a run |
| `DELETE /v1/admin/evals/runs/{id}` | admin | Stops it |
| `POST /v1/admin/evals/runs/{id}/regrade` | admin | Grades it again |
| `PUT /v1/admin/evals/runs/{id}/{conversation}/{repeat:int}/{turn:int}/criteria/{criterion:int}/flip` | admin | A person flips a judge's mark |
| `DELETE /v1/admin/evals/runs/{id}/{conversation}/{repeat:int}/{turn:int}/criteria/{criterion:int}/flip` | admin | The flip taken back |
| `GET /v1/admin/evals/runs/{id}/{conversation}/as-file` | admin | A conversation of a run written back as an eval file |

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

| Feature | What it does | Where it lives |
| --- | --- | --- |
| Where chats are kept | `Api:Sessions:Store` is `memory` (the default) or `mongo`, with `Api:Sessions:Url` | `LouisAgent.Api/Config/SessionStoreOptions.cs` |
| Surviving a restart | In MongoDB a chat's opening (`sessions`) and each turn (`turns`) are kept, and a chat is read back after a restart | `LouisAgent.Api/Sessions/Store/Mongo/` |
| Kept for a while | A chat is dropped 30 days after its last message (`Retention`), by a TTL index in MongoDB | `MongoSessionStore.cs` |
| The turn log | A line per finished turn in `turns-YYYY-MM.jsonl`, which the admin's overview reads | `LouisAgent.Api/Sessions/Log/TurnLog.cs` |

## Accounts

`LouisAgent.Accounts` adds sign-in to a site, on ASP.NET Core Identity with SQL Server through EF Core. Without
`Accounts:SqlUrl` every account call is a quiet no, so a site without accounts still runs.

| Feature | What it does | Where it lives |
| --- | --- | --- |
| Identity's own routes | Register, sign in, confirm an email, resend it, forget and reset a password, under `/account` | `LouisAgent.Accounts/Endpoints/AccountRoutes.cs` |
| The person | `/account/me`, `PUT /account/profile`, `/account/password`, `/account/logout`, and `DELETE /account` to delete it | `LouisAgent.Accounts/Endpoints/AccountRoutes.cs` |
| Sign in elsewhere | Google, Microsoft and LinkedIn (through OpenID Connect), linked and unlinked at `/account/external/{provider}` | `LouisAgent.Accounts/` |
| Passkeys | Add, list and remove passkeys, and sign in with one, under `/account/passkeys`. An account can have `Accounts:MaxPasskeys` of them, 10 by default | `LouisAgent.Accounts/Endpoints/AccountRoutes.cs` |
| Two-factor | An authenticator app (TOTP) and recovery codes. A new app takes the old one's place only with its first code | `src/web/LouisAgent.Web.Accounts`, `LouisAgent.Accounts/Endpoints/TwoFactor/` |
| Tenants | A person has one account, and a membership says which tenant they are in. The address names only the product, and a new account joins the product's open tenant when it names one. A person chooses among their own, and every signed-in call to an agent route checks it | `LouisAgent.Accounts/Tenants/` |
| Migrations | The database is brought up to date as the host starts. One that holds accounts waits for your word, `Accounts:CopyTakenBefore`, that a copy was taken | `LouisAgent.Accounts/Store/AccountsMigrator.cs` |
| Mail | A sender behind Identity's `IEmailSender`; the one shipped logs the mail instead of sending it | `LouisAgent.Accounts/Mail/LogEmailSender.cs` |

These are the accounts' routes. The first nine are ASP.NET Core Identity's own, mapped by `MapIdentityApi`, and the
rest are ours. `LouisAgent.Accounts/Endpoints/AccountRoutes.cs` maps both.
A route marked "signed in" needs the person's cookie. The others are open, since a person who registers, arrives from
a provider or signs in with a passkey has no sign-in cookie of ours yet.

| Route | Access | What it does |
|---|---|---|
| `POST /account/register` | open | Makes an account |
| `POST /account/login` | open | Signs in with an email and a password, and gives a cookie. Ask for it with `useCookies=true` or `useSessionCookies=true`; without either the answer is a 400 |
| `GET /account/confirmEmail` | open | Confirms the email from the link sent to it |
| `POST /account/resendConfirmationEmail` | open | Sends that link again |
| `POST /account/forgotPassword` | open | Sends a code to reset the password |
| `POST /account/resetPassword` | open | Resets it with that code |
| `POST /account/manage/2fa` | signed in | Turns two-factor on or off, and makes recovery codes |
| `POST /account/authenticator` | signed in | A key for a new authenticator app, and a proposal the browser keeps. Nothing changes on the account |
| `POST /account/authenticator/confirm` | signed in | With the new app's first code, puts it in the old one's place, ends the old app, its recovery codes and the other sign-ins, and gives ten new codes |
| `GET /account/manage/info` | signed in | The account's email and whether it is confirmed |
| `POST /account/manage/info` | signed in | Changes the email or the password |
| `GET /account/me` | signed in | Who the person is |
| `PUT /account/profile` | signed in | Changes their profile |
| `POST /account/logout` | signed in | Signs them out |
| `DELETE /account` | signed in | Deletes the account |
| `GET /account/providers` | open | The outside sign-ins this site offers |
| `GET /account/tenants` | signed in | The person's own tenants for this product, each with its id, name and whether it is the chosen one. A paused one is left out |
| `PUT /account/tenant` | signed in | Chooses one of their own tenants. Any other id is a 404 |
| `GET /account/external/{provider}` | open | Sends the person to a provider to sign in |
| `GET /account/external/callback` | open | Where the provider sends them back |
| `POST /account/external/code` | open | Takes the second step's code after a provider |
| `DELETE /account/external/{provider}` | signed in | Unlinks a provider |
| `POST /account/password` | signed in | Sets a first password on an account made through a provider |
| `POST /account/passkeys/options` | signed in | The options to make a passkey. A 400 when the account has `Accounts:MaxPasskeys` of them: take one off first |
| `POST /account/passkeys` | signed in | Adds the passkey made. The same 400 at the limit |
| `GET /account/passkeys` | signed in | The person's passkeys |
| `DELETE /account/passkeys/{id}` | signed in | Removes one |
| `POST /account/passkeys/request-options` | open | The options to sign in with a passkey |
| `POST /account/passkeys/login` | open | Signs in with one |

At an address no product lists, every route under `/account` answers 404. Its `detail` is `NoProductHere`, and it names
no address.

## The site's own API

`LouisAgent.SiteApi` is the API program behind louis-agent.dev. It adds routes of its own beside the framework's,
and they belong to the site, not the framework.

| Route | Access | What it does |
|---|---|---|
| `GET /v1/site/now` | open | The /now report, read from GitHub and kept 15 minutes (`src/site/LouisAgent.SiteNow`) |
| `GET /v1/site/cv` | open | The CV's data |
| `GET /v1/admin/cv` | admin | The CV, for its editor |
| `PUT /v1/admin/cv` | admin | The CV, saved |

---
[Docs index](../README.md) · Related: [the catalogue](README.md), [LouisAgent.Api](../projects/LouisAgent.Api.md),
[LouisAgent.Accounts](../projects/LouisAgent.Accounts.md), [Safety](safety.md)
