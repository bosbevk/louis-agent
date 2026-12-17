# LouisAgent.Mcp — design

> **Kind:** host (a library that *serves* our tools to an outside client, over stdio or ASP.NET Core, Streamable HTTP;
> an agent that *uses* another server's tools is [LouisAgent.Core.Mcp](LouisAgent.Core.Mcp.md)) ·
> **Path:** `src/hosts/LouisAgent.Mcp/` · **References:** LouisAgent.Core (and through it LouisAgent.Abstractions),
> ASP.NET Core, the ModelContextProtocol SDK and its ASP.NET Core part · **Docker service:** `mcp-server`
> **Also shows:** `component`

![The MCP server, and its parts: the tools in sync, the feeds as resources, and its two transports](diagrams/LouisAgent.Mcp.svg)

## Purpose

This host hands louis-agent's tools, and the packs' data feeds, to any
[Model Context Protocol](https://modelcontextprotocol.io) client: Claude Desktop, Rider, or an agent built on another
SDK.

The thing to know is that it has **no model of its own**. The client's model decides which tool to call, one call at
a time. If you want louis-agent to do a whole task by itself, use the API's sessions instead
([which interface to use](../AGENT_COMMUNICATION.md#which-interface-to-use)).

The rest of this doc follows the server from start-up: how it starts without a model, the two ways a client reaches
it, the tools it keeps in step, the feeds it serves as resources, the key over HTTP, and what it never offers.

## How it works

![The MCP server: from a client's call to the engine's tools, and the notice back when they change](diagrams/LouisAgent.Mcp-how-it-works.svg)

### 1. Starting up without a model

A program asks `McpHost.CreateBuilder(args)` for its builder, names its parts and its catalogue on it with `Mcp()`
among them, and calls `RunMcpAsync()`. The server runs on that one host: `Mcp()` registers the MCP SDK's server on
the builder's own services, with a tool host made from the host's catalogue and services the first time a tool asks,
never from the context, by `AgentHost.BuildToolHost(catalog, services)`. That gives it the same engine and skills as
every other host. The only difference is the chat client: it's a stand-in that refuses to be called, since the model
is the client's.

### 2. Stdio or HTTP

`Mcp:Transport` picks how clients reach it, and so which host it runs on. `stdio` is the default: the client starts
the server as a child process and talks to it over its input and output, on .NET's console host. `http` is
Streamable HTTP, through `MapMcp()` on a web host behind the key, for clients on another machine. Since the setting
decides which builder is made, `CreateBuilder` reads it ahead, through a builder made only for that, so it comes from
the same places in the same order as the real host's settings: appsettings, user secrets in Development, the
environment (`Mcp__Transport`) and the command line (`--Mcp:Transport=http`), the later winning. The choice is kept
on the host's services, and the MCP server registers the matching transport from it. A value that names neither
stops the start, naming `Mcp:Transport`. In the container HTTP is port 8080,
which shows up as `127.0.0.1:${MCP_PORT:-5090}` on your PC.

The setting is read once, as the `McpTransport` enum (`McpTransportSetting`, in `Transport/`). Any other value stops
the start-up.

*Decided in:* CL57.

### 3. The tools, kept in step

`EngineToolSync` copies `AgentEngine.Tools` into the MCP tool collection, and keeps the two in step. So when a
skill is approved or the skills are reloaded, `UseSkill`'s list of skills changes, and clients get told with
`notifications/tools/list_changed`.

Each tool goes out with MCP's four annotations, read from the effect the engine put on its function
(`ToolEffect.Of`): `readOnlyHint`, `destructiveHint`, `idempotentHint` and `openWorldHint`. So a client sees that
`GetStatus` only reads, that `ResetHard` destroys work and may run the repository's hooks, and that `Push` reaches a
remote and may overwrite it, and can ask its person before the risky ones. A tool with no declaration, such as a host's own tool
class without a `[ToolEffect]`, goes out as MCP's defaults, destructive and open-world.

`SkillsToolProvider` adds one read-only tool of its own, `GetSkillDocumentation`, which hands a client the
guidance the agent itself reads. Its `[McpServerTool]` says so with the same four annotations: read-only,
idempotent and closed-world. The skills the agent keeps reach a client through the engine's `UseSkill`, published
with the other tools: its description lists the approved skills, and a call reads one by name or runs it. MCP has a
standard of its own for skills, SEP-2640, which serves a skill's files as `skill://` resources with `skills/list` and
`skills/get`. The SDK has it since 2.4.0, as an experimental package of its own,
`ModelContextProtocol.Extensions.Skills`, which this host doesn't use.

### 4. The feeds as resources

`FeedResources` turns each feed in the catalogue (`AgentCatalog.Feeds`) into one resource: `feeds://{name}`, with the
feed's description, as `application/json`, read whole when a client asks. They're built once at start-up, and the
SDK answers `resources/list` and `resources/read` itself. `McpPrimitives.Add` sets up the tools and the resources
for both transports.

*Decided in:* F56, [ADR 0072](../adr/0072-feeds-are-mcp-resources.md), [ADR 0070](../adr/0070-packs-publish-data-feeds.md).

### 5. The key, over HTTP

Over HTTP a client needs a key: `Mcp:ApiKey`, the server's own, apart from the API's, so each is changed on its own.
It's sent as `x-api-key` or
`Authorization: Bearer`, and compared in constant time by core's `HostAuth`, the same rule the API uses.

Without a key, the server refuses to start. The one exception is `Mcp:Auth` set to `off`, which says a machine may run it
open on purpose; then keep it on `127.0.0.1`, and leave `Agent:AuditHashKey` empty, since an open server with a
lasting hash key doesn't start. Over stdio there's no key, because the client started the server
itself as its own child process.

With a key or without one, a web page on another site gets no answer. A browser names the page a request comes from in
its `Origin` header, and the server refuses with 403 any request whose `Origin` isn't `localhost` or a loopback
address such as `127.0.0.1`, before it looks at the key. A page this machine serves under its network name is refused
too. Without the check, a page could point its own name at `127.0.0.1` and have a visitor's browser call the tools of a
server left open there, which is called DNS rebinding; MCP asks every server to check the header for this reason. A
program sends no `Origin`, so a client such as Claude Code, or another container, is not touched by it.

*Decided in:* FX18.

### 6. Recorded, and approval stays with you

Every call a client makes to the engine's tools is written down in the engine's audit record, the same as a call
from the agent's own tool loop. The tools this server publishes are the ones the engine's registry wrapped in the
audit, so a call that changes something has its start on the disk before it runs, and with no audit sink none runs at
all ([core's design, part 20](LouisAgent.Core.md)). `AgentHost.BuildToolHost` opens the sink as every host does: the
program's own, else the file under `Agent:LogDirectory`, and with neither the server doesn't start.

What the server serves of its own is outside that record, since the record is of the engine's tools.
`GetSkillDocumentation` hands a client the engine's built-in guidance from memory, with no arguments and no effect,
and no agent's model ever calls it, so its calls aren't recorded; nor are the feeds read as resources, which are
reads, not tool calls. `McpToolsTests` holds the list: every tool the server publishes is an engine tool, except that
one, so a second tool of the server's own fails it until it is recorded or named.

A record is not an approval. This server publishes the tools without the tool loop's guards or the per-turn approval
gate, so a client's calls are recorded, not approved, and approving the agent's own skills is never offered over MCP.
That stays with the user, and the client asks its person before a risky tool by the annotations above.

Each call's line names whom the server let in. `McpPrincipalFilter`, a filter `McpPart` puts around every tool call,
reads the transport: over stdio the caller is the person at this machine, named by the account the server runs as,
since the client started it; over HTTP it is the key, named by its setting, `Mcp:ApiKey`, which `McpKeyGate` puts on
a keyed request as a user of its own and the filter reads back only from there. With `Mcp:Auth` off nobody is
authenticated, so nobody is named and every line says *unattributed*. Every line's authority is *ungated*, since no
approval gate stands in front of these calls.

*Decided in:* F42.3.1, F42.3.3, [ADR 0144](../adr/0144-auditable-tool-execution.md).

Here's a client using it:

![A client using the tools: it lists and calls the engine's tools through the SDK's server, hears when they change, and reads a feed](diagrams/LouisAgent.Mcp-diagrams.svg)

These are the types involved:

![The types: the host adds the engine's tools kept in step, the feeds as resources and the skills as tools](diagrams/LouisAgent.Mcp-interface.svg)

## Structure

| File | What's in it |
|---|---|
| `McpHost.cs` | What a program calls: `CreateBuilder` (the builder for the transport), `RunMcpAsync` (that one host built and run) |
| `McpPart.cs` | `Mcp()`, the MCP SDK's server, the tool host and the published tools on the builder's services |
| `McpKeyGate.cs` | The key every HTTP request presents, and the refusal to start with none |
| `McpOriginGate.cs` | The refusal of a request from another site's web page, before the key |
| `McpPrimitives.cs` | What both transports publish, in one call: the engine's tools and the feeds |
| `Tools/` | `EngineToolSync` (engine tools → MCP tools, kept in sync), `SkillsToolProvider` (the agent's guidance, `GetSkillDocumentation`) |
| `Resources/` | `FeedResources` (feeds → resources), `ResourceScheme` (`feeds`) |
| `Transport/` | `McpTransport` (stdio or HTTP), `McpTransportSetting` (`Mcp:Transport`, read once, ahead of the host), `ChosenTransport` (the choice kept on the host's services) |
| `Config/` | `McpSettings`, the `Mcp` section's key and auth |
| `Messages/` | The errors, the log lines and the words a client reads (ADR 0009) |

## Configuration

It runs in its program, in the `mcp-server` container, over stdio or on the PC's own address.

![Where the MCP server runs: a client reaches its container over stdio or on 127.0.0.1:5090, and it reaches the collector and its folders](diagrams/LouisAgent.Mcp-deployment.svg)

It uses core's settings, without any `LLM_*`, plus its own `Mcp` section, `Mcp:Transport`, `Mcp:ApiKey` and
`Mcp:Auth`, and Docker's `MCP_PORT`. The
entry for Rider as a client is `demos/louis-agent/config/rider/rider-mcp-servers.example.json`.

**In stdio mode, stdout carries the protocol**, so logging goes to stderr only.

## Extending it

The steps are in [Change the MCP server](../guides/change-the-mcp-server.md). In short: the engine's tools show up
by themselves. A tool only for MCP is an `[McpServerToolType]` class, registered in both transports.

## Tests

The tests are in `src/tests/hosts/LouisAgent.Mcp.Tests`. They run the SDK's real client against the server's setup,
over two in-memory pipes, and check the feeds as resources with the tools beside them. `EngineToolSyncTests` reads a
published tool's annotations back through that client, a declared read and a declared effect, each with all four
hints as its method gives them. `StatelessHttpTests` runs this host over real HTTP, on a free port of the
machine. A client that cancels its call makes the running tool see it, and the host keeps no session. The key rule is
core's
`HostAuth`, tested in `HostAuthTests`, and the tools it publishes are tested where they live. To try it by hand,
[Change the MCP server](../guides/change-the-mcp-server.md#check-it-with-a-client) shows how: over HTTP, no key
gives 401 and the right key 200.

## Limits and plans

`Mcp:Auth` set to `off` runs the HTTP transport with no key at all, so it's for local use only. Without it, a missing key
stops the server before it listens, so it can't be left open by accident. Whoever calls a tool with the key off is
named by no one, so the record says *unattributed*, and the server won't start open while `Agent:AuditHashKey` is
set, so a caller nobody authenticated has their values hashed only under the key made for that run. A value a tool
marks `[ReadableInAudit]` is still kept readable: the packs mark the fields that name what a call worked on, such as
the workspace paths, the branches, refs and remotes' names, the projects and configurations, the scripts' and docs'
paths, the run ids and the flags that say how a call ran, each up to `Limits:Host:AuditReadableCharacters` (256 at
most) and never one holding `://`. That is right only while the port stays on the machine.

Over HTTP a slow tool is silent. On MCP's newest protocol the SDK sends the headers only with the tool's first message,
and the tools here send none before their answer. So a client whose timeout is shorter than the tool reports a failure:
100 seconds is the default of .NET's `HttpClient`, and a shell script or a test run may take ten minutes. The client
sets a longer timeout ([Choose the transport](../guides/change-the-mcp-server.md#choose-the-transport)).

Cancelling a call, or dropping its connection, reaches the running tool. A script, a skill's script, a build or a test run
stops with it, and the record calls it unknown, since it may have changed something first. A tool that doesn't listen for
the cancel finishes: a file or git tool, a package added or removed.

It publishes every toolset the instance can load. A client can't choose only some, the way an API session names its
toolsets.

## Related docs

[How the agents and endpoints talk § MCP](../AGENT_COMMUNICATION.md#mcp-clients-and-the-mcp-server) ·
[Architecture § MCP server](../architecture/05-building-block-view.md#mcp-server) · [Setup](../SETUP.md)

---
[Projects](README.md) · Previous: [LouisAgent.Web](LouisAgent.Web.md) · Next: [LouisAgent.Orchestrator](../../../demos/louis-agent/docs/projects/LouisAgent.Orchestrator.md)
