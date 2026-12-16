# Change the MCP server

> **How-to.** Change `src/hosts/LouisAgent.Mcp`, which hands the agent's tools to any MCP client: publish a tool or a
> feed, add an MCP-only tool, choose the transport, and check it with a client. **Elsewhere:** how it works in
> [LouisAgent.Mcp](../projects/LouisAgent.Mcp.md); why it has no model in
> [MCP exposes tools, not a model](../../../.claude/rules/design-rules.md).

![The MCP server at a glance: an outside client's model calls the engine's tools one at a time, over stdio or HTTP, and reads the packs' feeds as resources](diagrams/change-the-mcp-server.svg)

The MCP server has no model of its own: an outside client's model calls the agent's tools, one call at a time. It
builds the same engine the other hosts do (`AgentHost.BuildToolHost`) with a chat client that refuses to be called,
and mirrors the engine's tools into MCP.

## Publish a tool

Nothing to do here. Every tool the engine has is published, and `EngineToolSync` keeps the list in step: a pack's tool,
one of core's own, or an agent-built tool once it's approved. Clients are told with
`notifications/tools/list_changed`. So add the tool where it belongs, which is nearly always a pack
([Build a pack](build-a-pack.md), and [Change the engine](change-the-engine.md#add-a-tool) for what holds for any
tool). A pack's tools are already held to MCP's shapes by `PackConvertibilityTests`
([ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md)). Each goes out with MCP's four annotations, read from
the `[ToolEffect]` on its method ([Build a pack](build-a-pack.md#say-what-each-tool-does-to-the-world)), so declare
the effect there. An MCP-only tool says it on its own `[McpServerTool]`, as `GetSkillDocumentation` does.

## Publish a feed

Nothing to do here either. Every feed a pack lists (`IAgentPack.Feeds`, [ADR 0070](../adr/0070-packs-publish-data-feeds.md))
is a resource, `feeds://{name}`, set up by `McpPrimitives.Add` for both transports
([ADR 0072](../adr/0072-feeds-are-mcp-resources.md)). The API serves the same feed at `/v1/feeds/{name}`. Add the feed
in its pack ([Build a pack](build-a-pack.md)).

## Add an MCP-only tool

Some tools only MCP clients need. Today that is one, `GetSkillDocumentation` on `SkillsToolProvider`, which hands
a client the guidance the agent reads. To add one:

1. Put it in a class marked `[McpServerToolType]`, as `SkillsToolProvider` is, each tool a method with
   `[McpServerTool]` and `[Description]`s.
2. Register the class with `.WithTools<YourTools>()` in **both** transports, `RunStdioAsync` and `RunHttpAsync`, or it
   exists in one only.
3. Its texts are `Messages/McpText` and its log lines `McpLogMessage`
   ([ADR 0009](../adr/0009-message-text-as-enum-templates.md)).
4. Never expose a step that is the user's to take: approving agent-built tools or skill files stays in a chat
   ([ADR 0033](../adr/0033-what-the-agent-writes-has-a-scope.md)).

`McpHost.cs` holds the transports and auth only. A new class goes in a file and folder of its own (`Tools/`,
`Resources/`), and a new kind of primitive goes in `McpPrimitives.Add`, so both transports get it.

## Choose the transport

| `Mcp:Transport` | For | Notes |
|---|---|---|
| `stdio` (default) | A client that starts the server as its child process | stdout carries the protocol: log only through `ILogger` (stderr) |
| `http` | A client elsewhere, over Streamable HTTP (`MapMcp()`) | Needs its own key, `Mcp:ApiKey`, or it refuses to start unless `Mcp:Auth` is `Off`; a web page on another site is refused, key or not; `127.0.0.1:${MCP_PORT:-5090}` in Docker |

Any other value stops start-up with an error that names the two it takes (`McpTransportSetting`,
[ADR 0024](../adr/0024-choices-are-enums.md)). Set it as `Mcp__Transport` in the environment or
`--Mcp:Transport=http` on the command line; Docker's compose file passes its `MCP_TRANSPORT` on as `Mcp__Transport`.

**Over HTTP, set the client's timeout longer than the slowest tool it calls.** On MCP's newest protocol, 2026-07-28, the
server sends nothing back, not even the headers, until the tool has something to say. A shell script or a test run may
take up to ten minutes, and .NET's `HttpClient` gives up after 100 seconds unless it is told otherwise. The client then
reports a failure, and dropping the connection stops a script or a test run half way, while a git command or a package
edit finishes. Check what it did before calling it again. In .NET, hand the transport an
`HttpClient` with a longer `Timeout`:

```csharp
var http = new HttpClient { Timeout = TimeSpan.FromMinutes(11) };
var transport = new HttpClientTransport(options, http, ownsHttpClient: true);
```

Claude Code gives an HTTP server 60 seconds to start answering, and ends a call that says nothing for five minutes. The
server's `timeout` in its `.mcp.json`, in milliseconds, raises both
([its MCP page](https://code.claude.com/docs/en/mcp), [its variables](https://code.claude.com/docs/en/env-vars)). Over
stdio there is no such wait for headers.

## Check it with a client

![Checking it with a client: start the server over HTTP and see a call without the key refused, or add it to a client over stdio and list its tools](diagrams/change-the-mcp-server-flow.svg)

```bash
MCP_TRANSPORT=http pwsh demos/louis-agent/docker/up.ps1 up -d --build mcp-server
curl -s -o /dev/null -w "%{http_code}\n" -X POST http://127.0.0.1:5090/                             # 401 without the key
curl -s -o /dev/null -w "%{http_code}\n" -X POST -H "Origin: http://example.com" http://127.0.0.1:5090/  # 403 from another site's page
```

For stdio, add the server to a client from `demos/louis-agent/config/rider/rider-mcp-servers.example.json` and ask it
to list the tools. To try stdio by hand, pipe `initialize`, `notifications/initialized`, `resources/list` and
`resources/read` (with `{"uri":"feeds://shop-prices"}`) as JSON-RPC lines into the built server with
`PACKS=shop-prices`.

In code, `src/tests/hosts/LouisAgent.Mcp.Tests` runs a real client against the server over in-memory pipes
(`InMemoryMcp`). Its auth is core's `HostAuth`, tested in `HostAuthTests`, and the tools are tested where they live.

## Before you ask for a review

- [ ] A new tool lives in core or a pack, unless only MCP clients need it.
- [ ] An MCP-only tool class is registered in both transports, outside `McpHost.cs`.
- [ ] An MCP-only tool says its four annotations on its `[McpServerTool]`.
- [ ] Nothing writes to stdout in stdio mode.

---
[Guides](README.md) · [Docs index](../README.md)
