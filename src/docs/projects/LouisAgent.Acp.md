# LouisAgent.Acp — design

> **Kind:** host (a library, JSON-RPC over stdio) · **Path:** `src/hosts/LouisAgent.Acp/` · **References:**
> LouisAgent.Core · **Docker service:** `acp-server`, one container per Rider chat
> **Also shows:** `component`

![Rider's chat host, and its parts: the protocol, sessions and files, and Rider's own tools](diagrams/LouisAgent.Acp.svg)

## Purpose

This host puts louis-agent inside JetBrains Rider's AI chat, using the
[Agent Client Protocol](https://agentclientprotocol.com). Rider sends your prompts, with any files you attached, and
the server streams back the model's thinking, its text, and a card for each tool call.

The rest of this doc follows one prompt: the messages on the wire, the session it belongs to, how the prompt is
built from what you attached, how your files are found inside the container, Rider's own tools, the cards, the
commands and the cost line, and what the log keeps.

## How it works

![One prompt from Rider: the server starts a session, streams the engine's updates back, and ends with the prompt's result](diagrams/LouisAgent.Acp-how-it-works.svg)

### 1. Messages, one per line

Rider and the server talk over stdin and stdout, one JSON-RPC message per line. Requests run side by side. A
`session/cancel` is handled straight away, and cancels that session's turn.

The server reads until Rider closes the line or the host is asked to stop, and however it stops reading, a failure
too, it waits for every request it started to answer before its run ends. A read of stdin can't be cancelled once it
waits, on Windows or on Linux, since .NET's `Console.In` reads on the thread that asks. So `StoppableLineReader` makes
each read off the server's thread and hands only the wait for it the host's stop. When the stop comes, the server
stops waiting, the read is left blocked until the process ends, and any line it brings later is never taken, so no
request runs twice or after the stop. The requests already started then finish, a prompt still unwinding sends its
cancelled reply, and the host's grace bounds all of it.

A line that is JSON but can't be a request, one that isn't an object or has no method that is a string, is answered
with JSON-RPC's Invalid Request, -32600, with no id, and the server reads on.

### 2. Sessions

A session (`AcpSession`) is a working directory plus a history. Sessions live in memory for as long as the container
does. Rider starts a new container for each new chat (`pwsh demos/louis-agent/docker/up.ps1 run --rm -T acp-server`),
so a chat and its container begin and end together.

### 3. Building the prompt

The model's prompt is built from the blocks Rider sends. A `text` block is used as it is. An embedded `resource`
block is put inline. A `resource_link` is read from disk, but **only when you attached it**. The file that just
happens to be open in the editor isn't sent. An attachment is cut at the host's
`Acp:Limits:AttachmentCharacters`, 100,000 characters by default, and says so; the server reads that limit from
the host's configuration as it starts, and a value out of range stops it there, naming the key.

### 4. Finding your files

Rider sends Windows paths, and the server lives in a Linux container. `Acp:MountMappings` maps one to the other,
like `C:\Users\you\RiderProjects=/repositories`. If no mapping applies, the server looks for the file by its last
path parts under the two folders a container mounts: `/workspace`, the main solution, and `/repositories`, your other
repositories. A file that still can't be found is passed to the model as "could not be read — not inside a
mounted folder". It's never guessed.

### 5. Rider's own tools

Rider runs an MCP server with tools of its own. When the host starts, `RiderToolDiscovery` asks it for those tools in
the background, and hands each one to the engine as `rider_{name}`, its description marked `[Rider IDE]`. The engine
only logs each tool it is handed: running one needs a whole MCP client, so the agent can't call Rider's tools yet.
`RiderOptions` reads where Rider's server is, `Acp:Rider:Endpoint`, whether to ask it at all,
`Acp:Rider:AutoDiscover` (on unless it's `false`; a container's settings file turns it off), and the path Rider
knows the project by, `Acp:Rider:ProjectPath`.

The endpoint is Rider's default port, `http://127.0.0.1:64482`, unless it's set, and a blank counts as not set, so
an empty key in a launch profile or a compose file still finds Rider. `RiderTools()` binds the section the way every
part binds its settings: the host's services hold it as options, and a check runs as the host starts, so an
endpoint that isn't a web address (`rider:1234`, with no `http://`) stops the start and names `Endpoint`, instead
of the discovery failing quietly in the background later. The discovery itself is handed its settings as the host
is composed, since it is named then, before the host's services exist.

This lives in the ACP host, not in core, because only Rider's chat needs it. The coding-acp program hands it in
with `RiderTools()` on the builder, which hands it to `HostServices.Discovery`, `AgentHost.Build` starts it, and no
other host asks Rider for anything.

*Decided in:* CL57.

### 6. Tool cards

Each tool call shows up in Rider as a card. It starts as a `tool_call`, in progress, and ends with a
`tool_call_update`, completed or failed, with a preview of the output. The card's kind is guessed from how the
tool's name starts, so Rider can show a fitting icon: `Read`, `Get`, `List` and `Show` are read, `Search` and `Find`
are search, `Write`, `Create` and `Update` are edit, `Fetch` is fetch, and a shell or `DotNet` tool is execute.
Anything else is other.

A call the host's approval policy asks about first doesn't run when the model makes it. The turn ends waiting on it,
and `TurnRelay` puts each such call to Rider through the protocol's own `session/request_permission`, which is the one
request the server sends Rider rather than answers. Rider shows the call with the choices the server sends it. For
most questions there are three: allow once, allow this call in this chat, or reject. The second is the engine's
approval for this chat: the same tool with exactly the same arguments runs unasked for the rest of the chat.

Your host can also have a call asked about every time, for a tool where one yes must never cover the next call. The
engine marks such a question, and Rider is then given two choices, allow once or reject. Should a reply name the allow
for this chat all the same, it is a rejection like any other choice that wasn't offered.

Each answer is kept on the chat as the API's answer route keeps it, and once every call has one, the turn they send is
relayed like any other: the allowed calls run and the rejected ones are told to the model. `PermissionAsk` reads
Rider's reply carefully. A cancelled request, an error, or a choice it never offered is a rejection, so nothing runs
on an answer the server doesn't understand.

One thing the server can't see. The protocol lets a client
[allow or reject a request by its user's own settings](https://agentclientprotocol.com/protocol/tool-calls), so Rider
may answer a permission request by itself, a call asked every time among them, and then no person sees the question.
The reply looks the same as a click, so neither this server nor the engine can tell the two apart. If a person has to
see such a call, check what Rider is set to do.

The server's own requests carry string ids, `agent_` and a fresh guid, so `ClientRequests` can tell Rider's reply to
one apart from Rider's own requests, which have a method, and hand it to the request that waits. A `session/cancel`
while Rider is still asking stops the wait: the call is rejected, and the prompt ends cancelled.

### 7. Commands, and usage

`/help`, `/tools`, `/skills`, `/approve`, `/reject` and `/usage` are answered by the engine without the model. `/help`
lists them all, a line each, `/tools` lists the agent's tools and which of them wait for your yes, and a mistyped one,
such as `/usgae`, is answered with the command it looks like.

Every turn's usage line goes to stderr, as `[ACP] Usage: …`, which lands in Rider's `idea.log`. With
`Agent:UsageInChat` set to `true`, it's also added to the chat after the answer, in italics, as its own message chunk. That's off
by default, because in Rider it becomes part of the conversation. A cancelled or failed turn still counts toward the
session, but adds nothing to the chat.

*Decided in:* F3.

### 8. What the log shows of a prompt

What a developer types is personal data once the host runs for anyone else. So the log doesn't show it. The raw
parameters and the prompt's first 300 characters are logged as a keyed hash and a length, like
`Prompt: 412 chars: #3f9c0a1b2d4e (412)`. On your own machine, `Agent:LogContent` set to `full` shows the text. The protocol on
stdout doesn't change either way. Paths to a developer's own files do stay in the log; those are out of scope.

The audit record names the person at this machine on every line of a prompt's turn, by the operating-system account
the server runs as, since Rider started it for the person at the editor. `PromptHandler` sets it around each turn,
so an approval answered on Rider's card is written under the same name.

*Decided in:* F18 step 4f, F42.3.3.

Here are the pieces:

![Rider's chat: from AcpHost through the prompt handler to Rider, and back](diagrams/LouisAgent.Acp-diagrams.svg)

These are the types involved:

![The types: the server holds a session per chat, a handler builds each prompt and relays the engine's turn, and Rider's tools are found over MCP](diagrams/LouisAgent.Acp-interface.svg)

## Structure

| File | What's in it |
|---|---|
| `AcpHost.cs` | The one call a program makes: `RunAcpAsync` on the host the builder made, which asks it for its context; then `new AcpServer(engine).RunAsync()` |
| `AcpServer.cs` | The message loop and the dispatch (S, CL15: the flow only); its reader and writer are constructor arguments (stdin and stdout in Rider, a script and a buffer in the transcript test) |
| `Protocol/` | `JsonRpcWriter` (one JSON-RPC message per line on stdout, under a lock; a reply decided after the host's stop is still written, on a short token of its own), `AcpCapabilities` (the `initialize` reply), `NewSessionReply` (the `session/new` reply), `JsonRpcErrorCodes` (the codes JSON-RPC 2.0 sets aside, by their names), `ClientRequests` (the server's own requests to Rider, each waiting for the reply that names its id) |
| `Protocol/Envelopes/` | The four shapes a JSON-RPC message takes on the wire, each a record the writer serializes: `JsonRpcResult`, `JsonRpcError` with its `JsonRpcFailure`, `JsonRpcNotification`, and `JsonRpcRequest` for a request of the server's own |
| `Protocol/Prompts/` | Our answer to `session/prompt`: `PromptReply`, with its `StopReason`, `end_turn` or `cancelled` |
| `Protocol/Permissions/` | What `session/request_permission` carries: `RequestPermissionParams`, the `PermissionToolCall` it asks about, and the `PermissionOption`s with their `PermissionKind` |
| `Protocol/Updates/` | What a `session/update` carries: `SessionUpdateNotification`, and `SessionUpdate`, a union whose kind travels in `sessionUpdate` (`AgentThoughtChunk`, `AgentMessageChunk`, and in `ToolCalls/` the card's `ToolCall` and `ToolCallUpdate` with its `ToolCallStatus` and `ToolCardContent`), with `TextBlock` for text |
| `Prompting/PromptBuilder.cs` | The model's prompt from the content blocks: text, embedded resources, attached files read and capped, the file open in the IDE left out |
| `Paths/` | `ContainerPaths` (a Windows path from the IDE as the file in the container: `Acp:MountMappings`, the mount roots, the drive letter), `GitRoots` (the repository the active file is in) |
| `Turns/` | `PromptHandler` (one prompt's turn: the git root, a command or the model, the usage scope, the stop reason), `TurnRelay` (thinking, text and tool cards as `session/update`, and the calls waiting on the person put to Rider), `PermissionAsk` (one call put to Rider with three choices, or two where it is asked every time, and the answer read), `ToolCards` (a card's kind and output preview), `AcpSession` |
| `Rider/` | `RiderToolsPart` (`RiderTools()` on the builder, F140.1), `RiderToolDiscovery` (Rider's tools found and logged), `RiderMcpClient` (the MCP call to Rider), `RiderOptions` (the `RIDER_MCP_*` settings), `DiscoveredTool` |
| `Messages/` | The log lines, the words the model reads about an attachment, and the words the person sees (ADR 0009); in `Holes/` the records that fill them, by the enum they belong to, the log lines' in `Log/`, one record per line named for it, by what the line is about: the repository, the turn, a failure (ADR 0119) |

## Tests

The tests are in `src/tests/hosts/LouisAgent.Acp.Tests`. `AcpTranscriptTests` plays a recorded conversation and
pins everything the server writes to `AcpTranscript.json`, along with the prompt the model received. The pure parts
have tests of their own: `ToolCards`, `PromptBuilder`, `ContainerPaths`, `GitRoots` and `JsonRpcWriter`
([tests](tests.md#louis-agentacptests)). `PromptStoppedByTheHostTests` stops the server while the model is still
thinking and the server waits for its next line, on a reader that blocks and ignores its token as `Console.In` does,
and holds that the server's run ends normally and only after the prompt's cancelled reply.
`RequestsJoinedOnEveryWayOutTests` breaks stdin mid-prompt and holds that the prompt still answers first, and
`InvalidRequestTests` holds the -32600 answer. `PermissionAskTests` plays a model that calls a destructive tool under
a policy that asks, answers Rider's permission request five ways, and holds that the call runs only on one of the two
allows, never on a reject, a cancel or a choice the server never offered, and that the prompt ends either way. Under a
policy that asks every time it holds that Rider gets two choices, and that an allow for this chat runs nothing.
`AcpStopTests`, in `src/tests/hosts/LouisAgent.Acp.IntegrationTests`,
starts the server as a process on piped stdin and stops it with the operating system's signal mid-prompt
([tests](tests.md#11-the-acp-servers-tests)).

## Configuration

Rider starts a fresh `acp-server` container for each chat.

![Where the ACP server runs: Rider starts a container a chat and speaks JSON-RPC to it, and the server asks Rider's MCP server for its tools](diagrams/LouisAgent.Acp-deployment.svg)

It uses core's settings, plus its own `Acp` section: `MountMappings`, the three `Rider` settings above, and
`Limits:AttachmentCharacters`, how much of an attached file reaches the prompt (100,000 characters by default). A
program's `appsettings.json` names each at its default ([Setup](../SETUP.md)). Rider's
agent-server entry is `demos/louis-agent/config/rider/rider-acp.example.json`.

**stdout carries the protocol.** Anything written to `Console.Out` corrupts it, so all logging goes to stderr. That
holds when the server can't start too: the reason goes to the log on stderr, and the process exits with code 1.

## Extending it

The steps are in [Change the ACP server](../guides/change-the-acp-server.md). In short: a new method is a `case` in
`AcpServer.HandleRequestAsync`, with its handler in its concern's folder. A new kind of update is a record of its
own beside the others in `Protocol/Updates/`, named on `SessionUpdate` with its wire name, and a case in `TurnRelay`
that builds it. The server only ever translates.

## Limits and plans

Sessions end when the container does, and a chat can't be picked back up. The
[session architecture](../specs/SESSION_ARCHITECTURE.md) spec describes how keeping them would work.

## Related docs

[How the agents and endpoints talk § Rider](../AGENT_COMMUNICATION.md#rider-and-the-acp-server) ·
[Quick start § Rider](../../../demos/louis-agent/docs/QUICK_START_AGENT.md) · [Setup](../SETUP.md)

---
[Projects](README.md) · Previous: [LouisAgent.Cli](LouisAgent.Cli.md) · Next: [LouisAgent.Api](LouisAgent.Api.md)
