# How the Agents and Endpoints Talk

> **Reference.** The HTTP API, its event stream, the web app, Rider (ACP), MCP, and agent-to-agent messages.
> **Elsewhere:** the components in [Architecture](architecture/README.md), one turn inside the agent in
> [How a turn works](architecture/06-runtime-view.md).

Who connects to louis-agent, over which protocol, and what goes over the wire — from a browser or Rider, from another
program, and from another agent (the orchestrator). For what happens *inside* one turn (the model, tools and skills),
see [AGENT_INTERACTION.md](architecture/06-runtime-view.md).

## The big picture

![How the agents talk: the clients, the hosts, the engine and the model](diagrams/AGENT_COMMUNICATION-the-big-picture.svg)

Every host is a thin adapter around the same `AgentEngine`: it turns its protocol's input into a prompt and the
engine's streamed output (thinking, text, tool calls, tool results) back into its protocol. The MCP server is the
exception: it has no model of its own and only hands out the tools.

## Which interface to use

| You want… | Use | Why |
|---|---|---|
| To chat with the agent in a browser, review its changes, merge branches | Web app (served by **LouisAgent.Api**) | Chats, Files, Changes and Branches tabs on top of the API |
| To chat inside Rider | **LouisAgent.Acp** | Rider's AI chat speaks the Agent Client Protocol |
| A program (or another agent) to hand louis-agent a whole task and get the result back | **LouisAgent.Api** sessions | louis-agent runs its own tool loop server-side and streams what it does; the caller only reads the outcome |
| Another agent to use louis-agent's *tools* with its own model, one call at a time | **LouisAgent.Mcp** | MCP hands out raw tools; the calling agent does all the reasoning |
| Quick prompts in a terminal | **LouisAgent.Cli** | No network at all |

The difference between the last two matters for agent-to-agent setups. Through the **API**, the other agent delegates:
"fix this", and louis-agent decides how. Through **MCP**, the other agent *is* the brain and louis-agent is a toolbox —
no louis-agent judgement is involved. The orchestrator uses the API, because it wants louis-agent to do the whole fix.

## The HTTP API (LouisAgent.Api)

Base URL: `http://127.0.0.1:5080` for the main Docker setup, `http://127.0.0.1:5081` for the orchestrator demo. Bound
to `127.0.0.1` only.

**Versions.** Every route is under `/v1`, except `/health` (CL20, [ADR 0039](adr/0039-api-routes-under-v1.md)). A
client names the whole route, `v1/sessions`, and is configured with the host alone. A breaking change to a route's
shape adds `/v2` beside it, never a change in place. Resources are nouns: a create is a `POST` to the collection and
answers `201` with a `Location` header, a delete is `DELETE`, and an action no method names is
`POST /v1/{resource}/{verb}` (`/cancel`, `/stage`, `/merge`).

**Where the list of routes is.** Every route the hosts map, with who may call it and what it does, is in the feature
catalogue's [Hosts and the API](catalogue/hosts-and-api.md#the-http-api) page, and a test holds that list to the
code. The tables below are the wire: what each route takes and what it answers.

**Authentication.** Every `/v1` call must send the API's key, `Api:ApiKey`, as `x-api-key: <key>` or `Authorization: Bearer <key>`,
unless the route is marked open; otherwise the reply is `401`. The open ones are `/v1/prices`, `/v1/rates`,
`/v1/rates/display`, `/v1/limits` and the packs' feeds, `/v1/feeds`, `/v1/feeds/{name}` and `/v1/feeds/{name}/{id}` ([ADR 0070](adr/0070-packs-publish-data-feeds.md)); the admin portal's `/v1/admin` routes take the admin key instead. `/health` and the web app's own
files never need a key. The key is required: without one the API refuses to start, unless `Api:Auth` set to `off` says a
machine may run it open on purpose (FX18). Run with no key, it answers only requests made to `localhost` or a loopback
address, and refuses a page of another site with a `403`, even when it only links to a `/v1` address.

The above is a host without accounts. On a host with them each route says who may call it, so the key opens only what is
for another program, such as the chats, the skills and the identities' names. The admin and the workspace are the
operator's sign-in, and no key opens them ([who may call what](projects/LouisAgent.Api.md#on-a-host-with-accounts-a-route-says-who-may-call-it)).

**Errors** are JSON in Claude's shape, with a matching status code:

```json
{ "type": "error", "error": { "type": "conflict_error", "message": "This session is still answering a message; …" } }
```

| Status | When |
|---|---|
| `400` | Bad input: empty message, a path outside the workspace, nothing staged to commit, a branch that is already merged |
| `401` | The request didn't send the API's key |
| `403` | A secret file (`.env`, keys) or its diff was asked for |
| `404` | Unknown session or branch; a `/v1` path no route matches, or a known one with the wrong method (with the key) |
| `409` | The session is still answering; a merge would conflict (it is aborted); uncommitted changes block a merge |
| `413` / `415` | A workspace file is over the host's `Api:Limits:WorkspaceFileBytes` (1 MB by default) or binary; a `413` is also a visitor's message that is too long |
| `429` | A visitor's message past the chat's count |
| `503` | A kept session can't be opened right now, as when a toolset it uses has lost its setting, or its pack or identity is no longer on the host. It is still there, and answers again once that is back. The message gives the reason to the key and to a signed-in person; a visitor reads only that the chat is kept |

### Sessions: talking to the agent

A session is one conversation with its own history. An idle one is dropped from memory after the host's
`Api:Limits:IdleChat`, 4 hours unless it says otherwise, and read back from where sessions are kept on its next call.
That place is the host's `Api:Sessions:Store`: by default it is memory, so a restart ends every session, and with
`mongo` they are in MongoDB and come back after one. One message is answered at a time per session.

![Sessions: a client opens a session, sends a message and reads the reply as it streams, up to ten tool rounds a turn](diagrams/AGENT_COMMUNICATION-sessions-talking-to-the-agent.svg)

| Endpoint | Request | Reply |
|---|---|---|
| `POST /v1/sessions` | All optional. `task`, `run`, `service`: tags every usage record of the session (the orchestrator sends `fix:<error id>`, its run id and the service); each at most `Api:Limits:TagLength` printable characters, 200 by default. `toolsets`: the toolsets the session loads and keeps (F5; none gives `skills`). `role`: a built-in one at the session's level (F21, CL8: a mode such as `puls/voice-af` at depth 0; none gives the default mode, `louis-agent/voice`, CL9). `model` and `effort`: the pair the session runs on, such as `haiku` and `low`, both or neither (none gives the instance's own pair); only the operator's own chat may name a pair other than the default. `default_pair_only`: `true` holds the session, and every agent it asks, to the host's default pair; `AskAgent` sends it from a chat held to the default, and any caller may, since it only narrows. `location` and `time_zone` (IANA): where the user is (F22). `depth` (0 or 1) and `parent` are sent by `AskAgent` for a sub-session | `201` with `Location: /v1/sessions/{id}` and `{ "session_id", "created_at", "toolsets", "depth", "role", "model", "effort", "task", "run", "service", "parent" }`; a `400` for an unknown toolset, role, pair or time zone, for half a pair, for a pair the caller may not open, and for a toolset whose setting this instance lacks. When the instance can't open the chat, a visitor reads only to try again later, and the reason is in the log |
| `POST /v1/sessions/{id}/messages` | `{ "message": "…", "attachments": [{ "name", "content" }] }`; each attachment is cut at `Api:Limits:AttachmentCharacters`, 100,000 characters by default, as the session keeps it; `"carryOn": true` with no words carries the answer on after the chat was let past its ask budget, the API asking the model to carry on from where it stopped (F7.3). A visitor's chat takes `Api:Door:MessagesPerChat` messages, 50 by default, each up to `Api:Door:MessageCharacters` characters, 24,000 by default: one past the count is a `429`, one that is too long a `413`; an attachment with no `name` is a `400` | Server-Sent Events (below) |
| `POST /v1/sessions/{id}/cancel` | — | `{ "cancelled": true }`; the stream ends with stop reason `cancelled` |
| `GET /v1/sessions/{id}/approvals` | — | `{ "approvals": [{ "request_id", "stage", "outcome" }] }`: every request for approval the chat asked, in order, its `stage` `waiting`, `answered` (kept while its set waits) or `done` (settled in the history), and its `outcome` `approved`, `approved_for_this_chat`, `rejected` or `written_over`, none while it waits; read while no turn runs, so `409` during one, `404` for an unknown session. A client's cards show this, never a decision of their own. It doesn't say which requests are asked about every time; the `approval_request` event does |
| `POST /v1/sessions/{id}/approvals/{requestId}/answer` | `{ "answer": "approved" }`, `"approved_for_this_chat"` or `"rejected"`: the person's answer to one `approval_request`, nothing else. Approved for this chat also lets a later call in the chat to the same tool with exactly the same arguments run unasked, within the message's tool-round limit | `{ "status": "recorded", "outstanding" }`, how many requests still wait; nothing runs. `404` for a request the chat never made, `409` for one with its answer already (the first stands), for `approved_for_this_chat` on a request whose event said `each_time` (it still waits, for `approved` or `rejected`), or while a turn runs, `400` for a body whose `answer` is missing or names none of the three |
| `POST /v1/sessions/{id}/skills/{name}/decide` | `{ "decision": "approved", "hash": "…" }`, `"this_chat_only"` or `"rejected"`: the person's decision about a skill the agent made, the same one `/approve` and `/reject` take; `hash` is the one `skill_drafted` carried, so the decision holds only for the version the person was shown, and a rejection needs none | `{ "status": "decided", "reply" }`. `404` for a name no draft has (never made, or decided already), `409` for keeping another chat's draft, for a hash that isn't the version waiting (which still waits), or while a turn runs, `400` for a body with no decision, or an approval or a keep with no hash, `403` for a visitor's chat, as for both approval routes |
| `POST /v1/sessions/{id}/approvals/continue` | — | Server-Sent Events (below): the turn the answers send, the approved calls run and the rejected ones told to the model; `409` while a request waits, when none does, or while a turn runs |
| `GET /v1/sessions/{id}/budget/ask` | — | `{ "state" }`: where the chat stands at a budget that asks to go on, `none`, `waiting`, `refused` or `go_on` (F7.3, a site that takes the budgets) |
| `POST /v1/sessions/{id}/budget/ask/go-on` | — | `204` when the chat may go on: the owner's own chat is granted one more of the limit, a visitor's needs the owner's approval first; `409` with the reason otherwise. The answer then carries on with a message of `"carryOn": true` |
| `GET /v1/sessions/{id}` | — | `{ "session_id", "created_at", "last_activity", "busy", "toolsets", "depth", "role", "model", "effort", "tools", "task", "run", "service", "sub_sessions", "usage" }`: `tools` is how many tools the session's engine has; `usage` totals the session's finished turns (the object below), `null` when the API records no usage |
| `DELETE /v1/sessions/{id}` | — | `{ "deleted": true }` |
| `DELETE /v1/sessions/operations/{operation:guid}` | Host key and the UUID sent in `X-Session-Operation` on create | `202` means cancellation was accepted. Creation or removal may still be finishing. |

A peer has 30 seconds for a keyed create. At the deadline it returns cancellation and signals the create's work
to stop. If the child arrives late, the peer tries to delete it. When removal fails, the peer writes one warning per failed attempt
without session data. Retry cancellation with the same ID during the operation's retention window. After that
window, the peer's normal idle-session cleanup is the fallback.
| `GET /v1/toolsets` | — | `{ "default", "toolsets": [{ "name", "description", "available", "missing_settings" }] }`: what a session can load here, never the tool definitions |
| `GET /v1/roles` | — | `{ "default", "agent": [...], "subagents": [...], "lookups": [...] }`: the roles a session can choose, by level |
| `GET /v1/llm-profiles` | — | `{ "pairs": [{ "model", "effort", "default" }] }`: the pairs a session may open on, one for each profile the instance lists, its own marked |
| `GET /v1/model` | — | `{ "provider", "model" }` |

Closing the connection also cancels the reply. The API answers a command itself, so it never reaches the model:
`/help` (lists what you can type), `/tools` (the chat's tools, and which wait for your yes), `/skills`,
`/skills <Name>`, `/approve <Name> <Hash>`, `/reject <Name>` or `/usage` (the session's tokens and cost, by purpose). A
mistyped one, such as `/usgae`, is answered too, with the command it looks like, and that command isn't run. A lone word
that is near no command, such as `/foo`, is answered with where they are listed. Only the operator's own chat has commands, so
in a visitor's chat, and in one an agent asked for, the same words go to the model as an ordinary message.

### The event stream

The answer streams as Server-Sent Events shaped like Claude's Messages API. Thinking and text arrive as deltas inside a
block; a tool call and its result each arrive as one whole block. A trimmed example; the usage is the real total of the
order-total fix in [the cached demo run](https://github.com/bosbevk/louis-agent/blob/pre-cl10/samples/sample-output-cached/agent-comms.md) (11 requests):

```text
event: message_start
data: {"type":"message_start","message":{"session_id":"sess_2b84…","role":"assistant","toolsets":["files","git","dotnet"],"session_role":null,"model":"haiku","effort":"low"}}

event: content_block_start
data: {"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}

event: content_block_delta
data: {"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Let me read the failing code:"}}

event: content_block_stop
data: {"type":"content_block_stop","index":0}

event: content_block_start
data: {"type":"content_block_start","index":1,"content_block":{"type":"tool_use","id":"toolu_…","name":"ReadWorkspaceFile","input":{"relativePath":"src/OrderService/Api/OrderTotal.cs"}}}

event: content_block_stop
data: {"type":"content_block_stop","index":1}

event: content_block_start
data: {"type":"content_block_start","index":2,"content_block":{"type":"tool_result","tool_use_id":"toolu_…","content":"namespace OrderService; …","is_error":false}}

event: content_block_stop
data: {"type":"content_block_stop","index":2}

event: message_delta
data: {"type":"message_delta","delta":{"stop_reason":"end_turn"},"usage":{"input_tokens":24,"cache_creation_input_tokens":8899,"cache_read_input_tokens":578353,"output_tokens":2907,"requests":11,"cost":0.008351,"currency":"USD","unpriced":0,"display_cost":0.138068,"display_currency":"ZAR","display_symbol":"R","rate_as_of":"2026-10-09"}}

event: message_stop
data: {"type":"message_stop"}
```

| Event | Meaning |
|---|---|
| `message_start` | The reply has started: the session's id, the toolsets it loaded (F34) and its role, `session_role` (`role` is Claude's speaker, always `assistant`), and the pair the session runs on, `model` and `effort` (`null` when it names none, as on a host with no profile of its own). A subagent's start tells its parent's card who is working, even on a follow-up |
| `content_block_start` | A new block: `thinking`, `text`, `tool_use` (name and input) or `tool_result` (content, `is_error`) |
| `content_block_delta` | More `thinking_delta` or `text_delta` for the open block |
| `content_block_stop` | The block is complete |
| `message_delta` | The stop reason (`end_turn` or `cancelled`) and the turn's `usage` (below) |
| `message_stop` | The stream is complete |
| `budget_warning` | One of the site's budgets that is the visitor's own, a chat's or their day's, passed a warning on the way to its limit (F7.2); the data's `message` is the words to show, such as "This chat has used 80% of its spending limit.", and the answer goes on. It sits beside the blocks, so an open text block stays open. Not one of Claude's events: a client that doesn't know it skips it |
| `approval_request` | A call the host's policy asks about first, which waits unrun for the person's answer; the data has the `request_id` the answer names, the call's `tool_use_id`, the tool's `name`, its `input` and `each_time`, `true` when the call takes no yes for the chat, so a client can leave that answer out |
| `approvals_written_over` | The person's message wrote over a set of requests not every one of which had its answer: the engine rejected the whole set and nothing from it ran; the data's `request_ids` names each, an answered one too. It comes before anything else of the turn, and a typed command never sends it |
| `skill_drafted` | A skill the agent made in this turn, which no chat can use until the person decides; the data has its `name`, its `description` and its `hash`, the version it was made as, which a decision sends back, near the turn's end |
| `error` | The turn failed; the data is the error shape above (type `api_error`, `account_limit_error` when the model's account reached its limit, F8, `budget_error` when one of the site's own budgets reached its limit before the request was sent, F7.2, `budget_ask_error` when that budget asks to go on, F7.3, or `ending_missing_error` when an answer never called the tool its identity ends each answer with), plus the turn's `usage` when a model request had returned before the failure ([FX6](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/fixes/FX06-usage-on-failed-turns.md)) |

**In another currency** (F14): the usage object keeps `cost` and `currency` as charged and adds `display_cost`,
`display_currency`, `display_symbol` and `rate_as_of`, the cost in the server's display currency (`Agent:HostCulture` /
`Agent:DisplayCurrency`); when nothing is converted they repeat the charged figures, so a client can always show them.

**Usage** (F3) is Claude's usage object with the same four token fields, summed over every model request of the turn
(a turn can be several: one per tool round, plus any summary). As in Claude's, the four kinds don't overlap:
`input_tokens` is the uncached input. Added: `requests`, `cost` and `currency` (`null` when no request was priced:
"price unknown", never 0), and `unpriced`, the requests without a price. It is left out for commands (`/usage`,
`/tools` and the rest), when the API records no usage (`Agent:UsageLedger` off or no `Agent:LogDirectory`), and on an
`error` before any request returned. Claude clients ignore the extra fields.

Try it:

```bash
SID=$(curl -s -X POST http://127.0.0.1:5080/v1/sessions | jq -r .session_id)
curl -N -X POST http://127.0.0.1:5080/v1/sessions/$SID/messages \
     -H "Content-Type: application/json" -d '{"message":"What branch am I on?"}'
```

While a turn asks another agent (`AskAgent`, F5 and F127.3.1), that agent's own stream is passed through as it
happens, one `sub_session` event per event of the sub-session, so a client can show the work live (the delegation
card, Puls's Werk panel):

```text
event: sub_session
data: {"type":"sub_session","tool_use_id":"toolu_…","agent":"puls","event":"content_block_start","data":{…}}
```

`tool_use_id` is the `AskAgent` call it belongs to; `event` and `data` are the sub-session's own event, in the shapes
above. The sub-session's `message_start` names its role (`session_role`), the toolsets it loaded and the pair it ran on, since the call
names only an address. That is how a recorded eval run knows which pair each asked agent ran on: the run keeps it
beside the call that asked (`RanOn`), and the `asked-on` fact reads it. The recording keeps a slim copy of that start
beside the call's answer, `{"type":"message_start","message":{"model":…,"effort":…}}` with nothing else, and a free
replay streams that copy again, so it reads the same pair with no session's id in a recording that is committed. When the agent finishes, its answer comes back as that call's `tool_result`.

### Workspace and git endpoints

These don't involve the model; the web app uses them to show files and changes and to merge branches. Every path is
checked against the workspace, and a secret file's content is never shown: a diff only lists the file.

| Endpoint | Request | What it does |
|---|---|---|
| `GET /v1/workspace/entries?path=` | — | List a folder |
| `GET /v1/workspace/file?path=` | — | Read a text file, at most the host's workspace file size (1 MB by default) |
| `GET /v1/git/status` | — | Branch and changed files |
| `GET /v1/git/diff?path=&staged=` | — | One file's staged or unstaged diff |
| `POST /v1/git/stage` · `/v1/git/unstage` · `/v1/git/discard` | `{ "paths": [...] }` | Change the index or working tree; returns the new status |
| `POST /v1/git/commits` | `{ "message" }` | Commit what is staged: `201` with `Location: /v1/git/commits/{sha}`, and the new status |
| `GET /v1/git/branches` | — | Every branch, with how many commits it is ahead/behind the checked-out branch |
| `GET /v1/git/commits?count=` | — | Commits across all branches |
| `GET /v1/git/commits/{sha}` | — | A commit and its diff |
| `GET /v1/git/branches/{name}` | — | A branch's commits and the diff merging it would bring; the name keeps its slashes (`feature/x`) |
| `POST /v1/git/merge` | `{ "branch" }` | Merge into the checked-out branch (`--no-ff`); a conflict aborts it (`409`) |
| `DELETE /v1/git/branches/{name}` | — | Delete a merged branch |
| `GET /health` | — | `{ "status": "ok" }` |
| `GET /v1/prices` | — | The price table the API's usage ledger prices with (`config/prices.json`'s format, comments removed), for other hosts' `Agent:PricesUrl`; `404` when it has none. No key needed |
| `GET /v1/rates` | — | The exchange rates the API loaded (F14), in our `rates.json` format (`{as_of, base, source, rates}`), for other hosts' `Agent:RatesUrl` with `Agent:RatesFormat` set to `rates-json`; `404` when it has none. No key needed |
| `GET /v1/rates/display` | — | `{ display_currency, display_symbol, base, rate_as_of, symbols }`: the server's display currency and a symbol per currency, for the web app's currency picker. No key needed |
| `GET /v1/limits` | — | `{ file_bytes, chat_file_bytes, upload_bytes }`: the sizes, in bytes, the API holds a chat's file, all of a chat's files and an admin's upload to, read from the same `Api:Limits` it enforces, so a client can refuse a file before it sends it. The API still checks every request itself. No key needed |

Nothing here pushes: pushing is always left to you.

### Eval endpoints

A site's API that maps the evals ([LouisAgent.Api.Evals](projects/LouisAgent.Api.Evals.md)) serves four more, all
behind the admin key, or with accounts on the operator's sign-in. A run plays in the background after its start is answered, and its address answers it as it
goes and once it has ended, in the run's own JSON.

| Endpoint | Request | What it does |
|---|---|---|
| `GET /v1/admin/evals` | — | `{ "evals": [{ "name", "agent", "conversations", "lastRun" }] }`: every eval this host has, its last run in short |
| `POST /v1/admin/evals/{name}/runs` | `{ "kind": "live" \| "replay", "repeats": 1 \| 3 }` | Starts a run: `202` with `Location: /v1/admin/evals/runs/{id}`. Refused first: an unknown eval `404`; a body that doesn't read, other repeats, no data folder, a live run on a host that keeps no recordings, or a replay with no finished live run `400`; a run already going `409` |
| `GET /v1/admin/evals/runs/{id}` | — | The run as it is kept: its conversations, repeats, turns with their transcripts and marks, its status and why it couldn't finish; `404` for an id that names no run |
| `GET /v1/admin/evals/{name}/runs` | — | That eval's runs in short, the newest first; `404` for an unknown eval |

## The web app and the API

The web app is a Blazor WebAssembly app served by LouisAgent.Api from the same address, so it calls the API directly.

| Tab | Endpoints it uses |
|---|---|
| Chats | `POST /v1/sessions`, `POST /v1/sessions/{id}/messages` (renders the event stream: thinking, text, tool cards), `/cancel`, `DELETE` |
| Files | `/v1/workspace/entries`, `/v1/workspace/file` |
| Changes | `/v1/git/status`, `/v1/git/diff`, `/v1/git/stage`, `/v1/git/unstage`, `/v1/git/discard`, `POST /v1/git/commits` |
| Branches | `/v1/git/branches`, `/v1/git/commits`, `/v1/git/branches/{name}`, `/v1/git/commits/{sha}`, `/v1/git/merge`, `DELETE /v1/git/branches/{name}` |

Chats are kept in the browser (`localStorage`); the server only holds the session. In the Branches tab, merges and
deletes are queued: every click is kept and they run one at a time, in order, with each row showing "Merging…",
"Queued" or "deleting…".

## Rider and the ACP server

Rider starts `LouisAgent.Acp` (one container per chat) and talks [Agent Client Protocol](https://agentclientprotocol.com)
JSON-RPC over its stdin/stdout:

| Direction | Message | Meaning |
|---|---|---|
| Rider → agent | `initialize` | Handshake and capabilities |
| Rider → agent | `session/new` | Start a chat (its own history) |
| Rider → agent | `session/prompt` | A message, with attached files as `resource_link` or `resource` blocks |
| Rider → agent | `session/cancel` | Stop the reply |
| agent → Rider | `session/update` | `agent_thought_chunk` (thinking), `agent_message_chunk` (text), `tool_call` and `tool_call_update` (in progress → completed or failed) |
| agent → Rider | `session/request_permission` | A call the host's policy asks about first, with three choices: `allow_once`, `allow_always` (this call, with the same arguments, for the rest of the chat) and `reject_once`. A call asked about every time gets no `allow_always`. Rider's reply names the option, and a `cancelled` outcome or an option the server never offered runs nothing |

The file open in Rider's editor arrives as a `resource_link` too: the server uses it to find that file's git repository
and works there, but reads into the prompt only the files you attached. As in the API, `/help`, `/tools`, `/skills`,
`/skills <Name>`, `/approve <Name> <Hash>`, `/reject <Name>` and `/usage` are answered by the server itself, and so is
a mistyped one. With `Agent:UsageInChat` on, each answer ends with its usage line (F3).

Because stdout carries the protocol, what the logs put on the console goes to stderr.

## MCP clients and the MCP server

`LouisAgent.Mcp` publishes the engine's tools — files, git, `DotNet*`, scripts, web, skills, agent-built tools
— plus `list_skills`, `get_skill_info` and `get_skill_documentation`. It has no model: the client's own model decides
which tool to call (`tools/list`, `tools/call`), and the tool list updates live (`notifications/tools/list_changed`).
It also publishes every pack's data feed as a resource, `feeds://{name}` (`resources/list`, `resources/read`): the same
JSON the API serves at `/v1/feeds/{name}`, for the client's application to put in front of its model
([ADR 0072](adr/0072-feeds-are-mcp-resources.md)).

| Transport | For | Auth |
|---|---|---|
| stdio (default) | A local client that starts the server as a subprocess (Rider, Claude Desktop) | None needed: only the parent process can talk to it |
| Streamable HTTP (`Mcp:Transport` set to `http`, port 5090) | A remote client, e.g. an agent built on another SDK | `Mcp:ApiKey`, the server's own and never the API's, required: without it the server refuses to start, unless `Mcp:Auth` is `Off`. A request from another site's web page is refused with 403, key or not |

Approving agent-built tools is never possible over MCP: that stays with the user.

### The other way round: our agent as the client

An agent can also *use* another server's tools. A program names the servers in its settings, and each becomes a
toolset of its agent ([Use a server's tools](guides/use-a-servers-tools.md)). `LouisAgent.Core.Mcp` then speaks
Streamable HTTP to each one's single address, with `tools/list` as the host starts and every few minutes after, and
`tools/call` when the model calls a tool and the host's policy lets it run. Each call is sent once. A server that is
silent is asked again every 30 seconds, and it never stops the host from starting. Our own MCP server doesn't hand
those tools on.

A server whose settings say `ReadsLinks` gets one more tool, `{server}_read_link`. When its tools answer with a
`resource_link`, the model gets a handle of its chat in the address's place, and hands it to that tool, which sends
`resources/read` to the same address, once. A text comes back framed, and a picture or a PDF is kept as the chat's file
for a pack's tool to read. `resources/list` and templates are never asked for.

## Agent to agent: the orchestrator and louis-agent

The orchestrator ([its project doc](../../demos/louis-agent/docs/projects/LouisAgent.Orchestrator.md)) is a second agent built on `LouisAgent.Core`. It reads a
service's error log, decides what each error needs from a runbook per API method ([the runbooks](../../demos/louis-agent/docs/projects/orchestrator-runbooks.md)), and has
louis-agent fix the ones the runbook allows — over the same session API any client uses. It then checks louis-agent's work itself.

Besides the sessions, it calls `GET /health` at start-up and, in the demo, takes its prices and exchange rates from
LouisAgent.Api's `/v1/prices` and `/v1/rates` (`Agent:PricesUrl`, `Agent:RatesUrl`), so both agents' costs are
priced with one table and shown at one rate. Its triage can run on another model than the fixes, a local one included
(its own `Llm:Profile`; see [Local triage](https://github.com/bosbevk/louis-agent/blob/pre-cl10/docs/BENCHMARKS.md#local-triage-2026-10-12)).

![Agent to agent: the orchestrator triages each error, asks louis-agent for a fix through a session, and checks the fix before it counts](diagrams/AGENT_COMMUNICATION-agent-to-agent-the-orchestrator-and-louis-agent.svg)

### The messages between them

All of it is plain text in the session's messages; the structure comes from fixed formats both sides agree on.

**1. The error event** — what the service logged, one JSON line per exception. It is untrusted (it can contain user
input), so it is always fenced and labelled as data, never instructions:

```json
{ "id": "f47c2696c6ab", "service": "order-service", "method": "order-total", "arguments": "1003",
  "exception_type": "System.Collections.Generic.KeyNotFoundException",
  "message": "The given key 'SUMMER25' was not present in the dictionary.",
  "stack_trace": "   at OrderService.OrderApi.GetOrderTotal(Int32 id) in /demo/order-service/src/OrderService/Api/OrderTotal.cs:line 18 …" }
```

**2. The fix request** (orchestrator → louis-agent, built by `ServiceTools.FixPrompt`): the fenced event, the expected
behaviour taken from the runbook, and fixed steps — branch `fix/<method>-<error id>` from `main`, the smallest change,
a regression test in a new file, build and test, commit (never push or merge), then end with a `FIX-RESULT` line.

**3. The result line** (louis-agent → orchestrator), the last line of its reply:

```text
FIX-RESULT: {"status":"fixed","commit":"6385680","branch":"fix/order-total-f47c2696c6ab","tests":"15/15 passed","summary":"…"}
FIX-RESULT: {"status":"failed","reason":"…"}
```

The orchestrator reads the last such line. A model sometimes writes an unescaped quote inside `summary` or `reason`,
which makes the line invalid JSON; it is then read field by field instead of being lost
([FX8](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/fixes/FX08-fix-result-quotes.md)).

**4. The follow-up**, when a reply ends without a `FIX-RESULT` (louis-agent has 10 tool rounds per message, and a fix
can need more): `Continue the fix from where you stopped. Finish with the FIX-RESULT line.` The session keeps the
context, so louis-agent carries on where it stopped. The orchestrator sends up to three; in the cached demo run 4 of
the 10 fixes needed one, and none needed more.

**5. The decision** (the orchestrator's own model, last line of its triage):
`DECISION: <fixed|ignored|escalated|failed> - <one sentence>`.

### Trust: a claim is not proof

The `FIX-RESULT` is louis-agent's claim. The orchestrator only reports `fixed` after its own checks pass:

| Check | How |
|---|---|
| `VerifyFixCommit` | In git: the commit exists, is on the reported branch, which is checked out and starts from the tip of `main`; it is not on `main`; it changed files; the working tree is clean |
| `ReplayRequest` | Runs the failing API call again on the fix branch: it must answer `200` |
| `RunServiceTests` | The whole test suite, including louis-agent's regression test, must pass |

`CallLouisAgentFix` runs at most once per error: asked again, it says a fix was already requested and to verify that
one. Each agent also only has the tools its role needs: louis-agent has the coding tools but no access to the error tracker
or deployments; the orchestrator has no file, git-write or shell tools — it can only ask louis-agent, check, acknowledge
or escalate. A human merges the fix branches (in the web app's Branches tab).

### Where the conversation is recorded

Everything the two agents say is written to one Markdown file, `agent-comms.md`: per error, each message the
orchestrator sent (verbatim), each reply (a table of louis-agent's tool calls, its text and the `FIX-RESULT`), the
orchestrator's checks, and a summary — ending with a run summary table. Since F3 it also says what each part cost:
louis-agent's usage under each reply, triage + louis-agent + total in each error's summary, *Tokens* and *Cost*
columns in the run summary, and a run total split by agent (the figure to compare with the usage ledger's total for
the run id, `usage-probe -- --ledger`). Since F14 the costs are shown in the display currency, with the rate and the
USD charged under the run total. A real one from the cached demo run is in
[the cached demo run's `agent-comms.md`](https://github.com/bosbevk/louis-agent/blob/pre-cl10/samples/sample-output-cached/agent-comms.md) (the uncached "before"
is in [the first demo run](https://github.com/bosbevk/louis-agent/blob/pre-cl10/samples/sample-output/agent-comms.md); both at the `pre-cl10` tag); a shortened excerpt:

```text
## 2/13 · `order-total 1003` · KeyNotFoundException
### Orchestrator → louis-agent · message 1 · session `sess_71d9…`        (the fix request)
### louis-agent → orchestrator · reply 1 · 18 tool call(s) · stop: end_turn
Usage: 11 requests · 590k tokens (578k cached) · R0.14
| 3 | CreateBranch       | {"branchName":"fix/order-total-f47c2696c6ab"} | Success (no output). |
| 10 | WriteWorkspaceFile | {"relativePath":"src/OrderService/Api/OrderTotal.cs", …} | Wrote … |
| 14 | DotNetTest         | {"noBuild":true} | Passed!  - Failed: 0, Passed: 15 … |
| 17 | Commit             | {"message":"fix(order-total): treat unknown discount codes as no discount …"} | [fix/order-total-… 6385680] … |
FIX-RESULT: status fixed · commit 6385680 · branch fix/order-total-f47c2696c6ab · tests 15/15 passed
### Orchestrator actions and checks
- VerifyFixCommit(6385680, fix/order-total-f47c2696c6ab) → VERIFIED
- ReplayRequest(order-total 1003) → 200 order-total 1003: 35.00
- RunServiceTests → Passed! - Failed: 0, Passed: 15
### Summary   Decision: fixed
| Usage: triage      | 3 requests · 26k tokens · R0.049 |
| Usage: louis-agent | 11 requests · 590k tokens (578k cached) · R0.14 |
| Usage: total       | 14 requests · 616k tokens (578k cached) · R0.19 |
```

The orchestrator also keeps machine-readable records next to it (`decisions.jsonl`, `fixes.jsonl`,
`escalations.jsonl`, `acknowledged.jsonl`, with costs in USD), and LouisAgent.Api logs every tool call it ran. Both
agents write to the same usage ledger: the orchestrator's triage requests under `host: orchestrator`, louis-agent's
under the session the orchestrator opened, tagged `task: fix:<error id>`, the run id and the service, so one run's
cost can be totalled across both.

A failed or timed-out request fails that error, not the run: the error stays unprocessed and is triaged again on the
next poll ([FX7](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/fixes/FX07-timeout-ends-run.md)). Only Ctrl+C ends a run early.

## Agent to agent: one address for every call

An agent asks another agent by its address ([ADR 0117](adr/0117-one-address-for-every-agent-call.md), F127.3.1):
`{identity}` for an identity in its own voice (`seemeeu-guesthouse`), `{identity}.{role}` for one of its roles
(`puls.cook`), and either on another server with that server's name before a colon (`partner:shop`, F127.3.2). An
identity lists the addresses it may ask in code (`IAgentIdentity.Calls`), and its prompt lists
them too, so what the model reads is what the code checks. Its chats load core's `agents` toolset, and the model
calls `AskAgent(address, message, attachments)`, and may add `model` and `effort` to run the agent on another pair
than its own file names. Here's what that call does, in order.

It reads the address first, and refuses one the asker doesn't list, naming the ones it may ask. For an address on
another server, it finds that server in `Agent:AgentPeers` and reads its `GET /v1/identities` with that server's own
key from `Agent:PeerKeys`, keeping the answer for ten minutes. A server with accounts answers that key with the names
and which is the default, `voice` null and `packs` empty, which is all an ask needs. It refuses a server it doesn't
know, a key the server refuses, a server that doesn't answer, or an identity the server doesn't list, each with its
reason.

Then it works out which model the agent runs on, before anything is sent. An agent's voice file may name a pair in its
header, `metadata.model` and `metadata.effort`, and that is the pair an ask runs it on. An ask that names `model` and
`effort` itself runs it on that pair instead, and wins over the file. With neither, an ask of an agent on this server is
refused, naming this server's pairs; an agent on another server is sent no pair and runs on that server's own default.
For an agent on this server the pair must be one it runs, or the ask is refused naming those it does, and half a pair, an effort that
isn't one, or a pair named for a lookup agent is refused too. In a chat a visitor opened, the file's pair is set aside and
the server's default runs. A chat held to the default, which is a visitor's, a signed-in person's or one opened with
`default_pair_only`, asks only on that default: an ask that names another pair is refused, an agent whose file names
another is refused rather than moved, and so is a lookup agent whose model runs on another pair, all before anything
is sent. A conversation this chat already keeps with an agent goes on only on the pair it was opened on: an ask with no
pair carries on, and an ask naming another is refused.

Then it opens `POST /v1/sessions` on that server, or on `self` for this same API. It sends the identity, the role,
the pair, `depth: 1`, the parent turn (`{session}#{turn}`) and the user's place, and from a held chat
`default_pair_only`, so another server, which can't look up the parent, still keeps the child on its own default and
holds the child's own asks there too. The asked agent's own files decide its toolsets,
never the asker. It sends the message with the attachments the model named, and those come from the session, never
through the model's output.

It reads the asked agent's stream to the end, passing each event on as `sub_session`. If the answer comes back empty,
because the agent used all its tool rounds, it asks once more in the same session. Last, it returns the answer inside
an `<outside-text kind="agent-answer" name="{address}">` frame, so the asker's model reads it as another agent's
words rather than an order, with a line under it, built in code from the agent's own tool calls, each with the first
line of what that tool gave back:
`[Answered by acme, did: ShowPlace: Shown; SendLead: Sent]`. It says `no tools` when the agent only answered, and
`failed:` after a call that failed.

*Decided in:* FX11.

Every request to a server carries that server's own key, or `Agent:DefaultPeerApiKey` when it has none. Before
an address on another server is asked, the agents guide has the model tell the person their question goes there.

The chat keeps one conversation per address (at most 3; the oldest closed when a fourth starts), so asking the same
address again carries on where it left off, with its context and cached prefix. If that agent is still answering an
earlier message (`409`), the asker is told to wait; if its server can't open the session right now (`503`), the asker
reads the server's reason and the session stays kept, so a later ask goes on in it; if its session is gone (`404`), a
new one starts in the same call and the answer says so. `ReadAgentWork(address)` reads what an asked agent did, step
by step (what it was asked, also by a person carrying on in its window, what it said, each tool call with what it sent
and what came back, never its thinking), from its server's `GET /v1/sessions/{id}/work`, the latest 12,000 characters
when it is long. At the start of each of the chat's turns the engine reads the same route for each agent it asked, all
at once, and when the person wrote to one in its own window since the chat last saw its work, the turn is told so once,
before the person's words, with no word of the agent's. The chat's session deletes its kept agents on the peer when it
is deleted or dropped as idle; `GET /v1/sessions/{id}` lists them. Outside a chat (an MCP call) the session is
deleted at once.

A lookup agent is asked the same way (F127.5): `AskAgent(address, message, tool: "FetchUrl")` with its identity's
lookup agent, `puls.find-recipe` for `agents/puls/lookups/find-recipe/voice.md`, and one of the asker's own tools.
The address must be in the identity's `Calls` and name no server, since a lookup agent runs on this instance on a
local model (ADR 0081); its model is `Agent:LookupLlms`'s, sent as that profile's pair and never named in the ask or the file, at most 16 a user turn, never kept. A mode's prompt lists only the agents
among its `Calls`.

Any agent but a lookup agent may ask further, the ones its `Calls` allow: a lookup agent loading
`agents` is a `400`. Below the top a session's level is its role's folder, at any depth. An ask to an agent already in
its chain of asks is refused, so the cook can't ask the cook nor the voice that asked it; and no session opens deeper
than `Limits:Delegation:MaxDepth` (default 4). A turn may make at most 3 asks (first asks and follow-ups alike, lookup agents apart),
each stops after 5 minutes, and an asked agent's prompt has a budget (`Limits:Delegation:SubSessionPromptBudget`). Its usage records carry `parent`, so a ledger can total a chat with the agents it asked. An asker that relays
answers whole (`IAgentIdentity.RelaysAnswersWhole`, Puls) shows the answer as the agent wrote it, without its frame
or the line under it, and ends its turn there
([ADR 0079](adr/0079-show-a-specialists-report.md)). Measured against one agent answering everything:
[the delegation check](https://github.com/bosbevk/louis-agent/blob/pre-cl10/samples/sample-output-puls-check-repeat/README.md).

### A fixed order: sequences

Sometimes the order agents work in shouldn't be left to a model. A fix might always need the reader first, then the
fixer, then the reviewer. For that an identity declares a sequence (`IAgentIdentity.Sequences`, empty unless it
says so): a name, such as `fix-an-error`, and the addresses of its steps in order, each one an address from the
identity's own `Calls`, here or on another server. The model still calls `AskAgent`, but when the address it asks
is the first step of one of its identity's sequences, code runs the whole sequence (`SequenceRunner`) and the
model's message becomes the first message. The whole sequence takes one of the turn's three asks, and its steps
take none. A later step of a sequence is never asked on its own: the ask is refused, naming the sequence and the
address that starts it. A `tool` or `stronger` on an ask that starts a sequence is refused too, since a sequence
takes neither. An address in no sequence is asked exactly as before. A `model` and `effort` on the ask that starts a
sequence run every step on that pair; without them each step runs on the pair its own file names.

Before any step opens, the sequence is checked against its rules, in code (`IdentitySequences`). It needs at least
two steps, since one step is one ask. Every step must be an address in the identity's `Calls`. No address may come
twice in one sequence, and an address belongs to one sequence of an identity only, so which sequence an ask starts
is never in doubt. And every step is an agent, an identity's voice or one of its subagents, never a lookup agent,
which works with one of the asker's tools. A sequence that breaks one says `Error: the sequence fix-an-error can't
run:` and why.

Then the steps run one after the other, and each is held to the same checks as one ask: the address in `Calls`, an
agent it reaches here or a server whose identities list it, the depth cap and the chain of asks. The sequence's own
name, `{identity}.{name}`, joins the chain its steps are checked against, so no step can be the sequence itself.
Each step opens a new sub-session one level down, with the turn as its parent, so its usage rolls up and its events
stream as `sub_session` like any ask's. A step's conversation is not kept for a follow-up: asking the sequence again
starts every step fresh.

What each step is given is the sequence's choice (`StepInput`). By default a step gets the first message with the
answer of the step before under it. `WholeConversation` gives it the first message and every answer so far, each
under the step that gave it, and `PreviousAnswer` gives it only the answer before, as it came back. The first step
always gets the first message. Each answer handed on sits inside an `<outside-text kind="sequence-step">` frame
named by the step's address, so the next step's model reads it as another agent's words, not as part of its task.

A step's whole input is held to `Limits:Delegation:SequenceStepInputCharacters`, 50,000 characters by default:
about a quarter of the asked agent's 80,000-token prompt budget, and as much as any tool result may hold before the
guard summarises it. The first message is the asker's task, so it is never cut. If it alone is over the limit, the
sequence is refused before step 1 and no step is paid for: `Error: the sequence fix-an-error can't run: its first
message is … characters, more than the … a step's input may hold`. In `WholeConversation` the oldest answers are left
out whole until the rest fit, with a line that counts them. If the newest answer still doesn't fit, in any mode, its
text is cut from its end before it is framed, so its frame still closes, and a line after the frame says how many of
its characters were kept. A step is never refused halfway, since the steps before it are already paid for.

What a failed step does is the sequence's choice too (`StepFailure`). A step fails when its address is refused, its
server can't be reached, it runs out of time, or it answers nothing. By default the sequence stops there and says so:
`Error: the sequence fix-an-error stopped at step 2 of 3, triage.fixer: … Finished before it: (1) triage.reader
did: no tools.` With `RetryOnce` the step is asked once more, in a new conversation with the same message, and the
sequence stops as above if it fails again. With `Skip` the step is left out and the next one gets the answer before
it. A skipped step is always named in the answer, so it never goes unnoticed, and when every step is left out the
answer says no step answered.

The answer the asker's model gets is built in code: the last step's answer, framed the same way, with a line under
it that names each step and what it did, in the style of one ask's line,
`[Answered by the sequence fix-an-error, in this order: (1) triage.reader did: no tools; (2) triage.fixer was
skipped: …; (3) partner:shop did: SendLead: Sent]`. Another server needs nothing new to use a sequence: it asks an
identity here, and that identity's own asks run its sequences.

*Decided in:* F176, ADR 0117.

## What changes next

Planned features change parts of this page; each one's doc lists updating it in its *Docs* step.

| Feature | What changes here |
|---|---|
| [F39 Orchestration](plans/F39-orchestration.md) (F8-S4, moved there) | Results become tool calls: louis-agent reports with a `ReportFixResult` tool and the orchestrator decides with `RecordDecision`, read from the `tool_use` block in the stream; the `FIX-RESULT` and `DECISION` lines stay as a fallback |
| [F10 Route settings](features/F10-route-settings.md) | `POST /v1/sessions` takes a `profile` (`chat` or `task`, with its own tool rounds and thinking); the orchestrator asks for `task`, so most "continue" follow-ups go away |
| [F11 Usage tab](features/F11-usage-tab-and-reconciliation.md) | New endpoints: `GET /v1/usage`, `GET /v1/usage/sessions/{id}`, `GET /v1/budgets`, `POST /v1/estimates` |
| [F17 Orchestrator agent](../../demos/louis-agent/docs/features/F17-orchestrator-agent.md) | Triage becomes a routing workflow: a model classifies each error, the known paths (fix and verify, acknowledge, escalate) run as code, and an agent handles only the exceptions; the three checks become one `ConfirmFix` tool; the fix still goes to LouisAgent.Api the same way, and the comms log names the path |

---
[Docs index](README.md) · Previous: [How a turn works](architecture/06-runtime-view.md) · Next: [Architecture](architecture/README.md)
