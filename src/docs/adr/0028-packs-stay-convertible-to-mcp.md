# 0028. Packs stay convertible to MCP; MCP plugs in at the toolset

**Status:** Accepted · **Date:** 2026-10-19 (decided in the [platform plan](../../../ROADMAP.md)) ·
**Recorded:** 2026-10-19 · **Amended:** 2026-11-30 (F41.1, Louis's pick "Amend ADR 0028": every tool declares its
effect; then, from the review of PR #632, his pick "Reads hook-free, writes risky": the process sentence names code
the model or the workspace chooses, a git command that fires hooks among it; and with FX297, on his pick "Harden
the reads", the git reads turn off every program the repository could name; FX299, on his pick "Blank the drivers,
drop attr-source", does that for every attribute source by blanking the driver programs); 2026-12-08 (F42.3.2,
Louis's pick "Every method we describe": a tool method with no declaration is refused when its function is made);
2026-12-16 (F36.1, Louis's picks: an agent uses another server's tools); 2026-12-17 (Louis's pick "Keep the tools, stop
calls": a changed list stops the calls of open chats too); 2026-12-20 (F36.2, Louis's pick "Yes, add it (Recommended)":
a server's link is read only by our read tool, and a picture never enters the conversation)

## Context

Louis: "the rules must state then that this layer [should be convertible] to mcp quickly", and MCP only "if needed".
A business's own systems should plug in without our code, and our packs should be publishable to other agents. An
earlier draft listed an MCP server's tools when a session opened, which can't work: engines are cached per toolset
list (`AgentEngineFactory`), one engine holds one tool list (`ToolRegistry`), and `CreateTools` is synchronous
(`ToolsetDefinition`), so a list that changes after start would change open chats.

What the ModelContextProtocol 2.4.1 source says (read, not run): it uses the 2026-07-28 protocol revision by default,
probing with `server/discover` and falling back to `initialize` within a 5 s probe timeout; `serverInfo` is optional;
`list_changed` arrives only on a stream our client never opens; a listing carries `ttlMs` and `cacheScope` hints; a
server's list may vary with the authorization presented; annotations are untrusted unless the server is trusted;
clients should prefix tool names, and servers should return tools in a fixed order.

Considered: building `McpPack` now; async start and dispose on `IAgentPack`; `CreateTools` typed to `AITool`; listing
when a session opens; doing nothing.

A server's tool may answer with a link, MCP's `resource_link`, in place of what it made: a camera keeps its picture and
answers with a link to it. The 2026-07-28 specification has the client read such a link with `resources/read`, says a
link "is not guaranteed to appear in the results of a `resources/list` request", lets a client fetch an `https://` link
straight from the web, and lets a server answer a read with "input required", as it may a call. A link's address is the
server's choice, and the model never holds one. One engine serves every chat with the same tools, so a link kept for one
chat must be kept apart from every other chat's. And history is append-only ([0008](0008-history-is-append-only.md)): a
picture in the conversation would be sent again with every later request. Considered for the read (F36.2): a reader in
`LouisAgent.Abstractions` that a pack's tool calls; a read tool for each server, with the picture kept as the chat's
file; the links kept per host rather than per chat.

## Decision

- **Every pack is kept shaped so it could be served as an MCP server, or replaced by one**, with little or no new
  code. Nothing is converted until a real need comes.
- **MCP plugs in at the toolset:** the servers a host's settings name become one pack, `LouisAgent.Core.Mcp`'s, with one
  toolset for each server. The settings name the tools the agent may have, so the catalogue knows every name when it is
  built. The servers are listed as the host starts, after the catalogue is built, and one that doesn't answer is asked
  again until it does, so it joins the chats the API opens after that; a host with one engine for its whole run has what
  answered at its start. One that answered is listed again every few minutes, and one that then goes silent keeps its
  tools, with its reason saying since when. `list_changed`, `ttlMs` and `cacheScope` are ignored on purpose, and an open
  chat's tools never change.
- **A pack's tools** take plain data and return text, a failure as text with its reason; what they read from the
  session also arrives as a parameter; no description names an identity. A pack frames the outside data it returns,
  bounds its own output, keeps its guides as prose, reads its own settings and core's shared services, and names other
  packs instead of referencing them. A tool another server serves is the one exception: it throws when the call failed,
  so the model and the audit record are both told; where the failure is ours, it says whether the tool was not run or
  may have run. A call is sent once, also when the server asks for another round.
- **Every tool declares what it does to the world**, a pack's and core's alike, as MCP's four hints in a
  `[ToolEffect]` on its method: read-only, destructive, idempotent and open-world. Each answer comes from what the
  tool's code does, side effects included, and the reasoning is written in its pack's design doc. A tool that runs
  code the model or the workspace chooses (a command, a script, a build, a test, or a git command that fires the
  repository's hooks) counts as destructive and open-world, since that code can do more than the tool's description
  says. A tool method with no declaration is refused when its function is made; a function the engine didn't
  describe reads as MCP's defaults, destructive and open-world, and is recorded as assumed, so what was never said
  gets more care, not less. The engine reads the declaration once onto the tool's function, and every
  reader, the MCP server's annotations and an approval policy, asks the function, never the attribute.
  `ParallelSafe` implies nothing about a tool's effect.
- **A tool that needs a model takes `IChatClient`** (Microsoft.Extensions.AI) in its constructor, never a provider
  of ours, so someone using the tool on its own hands in their own model and our hosts hand in theirs. No pack
  references `LouisAgent.Core` or a provider (`.Anthropic`, `.Ollama`, `.OpenAi`); the pack that needs a model takes
  `Microsoft.Extensions.AI.Abstractions`, which the engine already uses. Our hosts hand that model through the
  program's catalogue: `AgentHost.Build` calls the catalogue's function with the instance's models, each already
  traced, replayed and written to the ledger, and the catalogue picks one for each pack by its profile's name. No
  pack context carries a model.
- **Tool names** are unique across the catalogue, MCP-safe, and come from one function, `AgentCatalog.NamesOf`.
  A server's tool carries its server's name first, and one public function makes the name.
- **A server's tools are pinned by a hash a person copied into the settings.** It covers the tools the settings name,
  under the server's own names, in name order: name, title, description, both schemas and the four hints. With no hash, a
  wrong one or a named tool missing, the server is unavailable. The reason names the setting, and the hash to copy or the
  tool that is missing, and never the server's address. A list that changes while the host runs takes the server off new
  chats, and no call goes out from an open one either: it keeps its tools, and each call ends as not run until the
  server gives the accepted list again, or a person accepts the new one with its hash and a restart. The
  server's version is logged and never compared. The hash says the words are the ones a person read, not that the server
  behaves.
- **A server's word about its tools counts only for a read, and only from a server the settings trust.** Such a tool that
  says it is read-only, and doesn't also say it is destructive, is read-only. Every other tool counts as undeclared, and
  `destructiveHint: false` relaxes nothing. Having a tool is not permission to run it: the host's policy says what runs.
  Our own tools' hints come from their declared effect (`ToolEffect`), never from `ParallelSafe`.
- **A tool that came from another server is never given out again** by our own MCP server.
- **A server's link is read only by our read tool, from the server that gave it**, and only a link that server's tool
  gave in the same chat, by a handle we gave the model, never its address. A link is forgotten after `LinksLastFor` or
  once `LinksKept` newer ones come. Nothing reads `resources/list` or a template, or fetches a link's `https` address
  ourselves. A picture or a file never enters the conversation: it is kept as the chat's file, where a pack's tool
  reads it with the model it was handed.

## Consequences

- `PackConvertibilityTests` holds the shapes, through the SDK's own `McpServerTool.Create` (a test-only
  `ModelContextProtocol.Core`), and that no pack's project reaches our engine or a provider; a review checklist holds
  the behaviour the test can't see.
- `EveryToolDeclaresItsEffectTests` fails on any pack's tool with no `[ToolEffect]`, and
  `EveryEngineToolDeclaresItsEffectTests` on any of core's. A classification that fails safe costs something: the
  info probes that run one fixed command, such as `DotNetSdkInfo`, stay declared destructive like the rest of their
  packs, so a policy built on the effect asks before them too. And every git command that writes fires the
  repository's hooks, so a policy asks before each commit. The git pack's reads turn off every program the
  repository could name: no optional lock, no filesystem monitor, no signature check, no external diff, and every
  driver program blanked, the five key families `filter.*.clean`, `filter.*.smudge`, `filter.*.process`,
  `diff.*.textconv` and `diff.*.command`, so a driver any attribute source names has nothing to run. A read that
  can't list them doesn't run. So the reads stay read-only, and a new read goes through `GitRunner.Read`.
- A server that is down when the host starts is off, with its reason shown, until it answers. A new server, or a changed
  list, takes a restart.
- A change is seen only when a list is read, so until then a call may still go out under the old words.
- A server's guide is a built-in skill its settings name, or none, so every prompt is still one we reviewed
  ([0018](0018-built-in-prompts-embedded.md)). A name that doesn't exist stops the start.
- A tool may fail in every round and the turn still ends in an answer: the loop's limit on failing rounds sits above its
  limit on rounds.
- Someone else's code runs as their own MCP server, never as a DLL in our process (F37 cut).
- A server reads links only where its settings say `ReadsLinks`, and then has one more tool, `{server}_read_link`, so a
  tool of its own may not take that name. Its read is held to a call's rules: the one address and reply cap, the call
  limit, no read while the list is refused, and sent once. A read from a trusted server is a read for the policy; from
  any other it declares nothing, so the default policy asks.
- A handle reads only in the chat that got it, so a chat brought back from a store starts with none, and a model that
  waits past `LinksLastFor` must call the server's tool again. A host that keeps no chat files reads a text and can't
  keep a picture, and a chat whose files are full refuses the next one, so a pack's tool forgets a picture it has read.
- A sound has no file kind a model reads, so it stays a line that says it was left out.

## Links

[Platform plan](../../../ROADMAP.md) (Part 2, Phases 2 and 8) · [0027](0027-engine-identities-and-packs.md) ·
[0006](0006-toolsets-per-session.md) · [0008](0008-history-is-append-only.md)

---
[Docs index](../README.md) · Related: [Architecture](../architecture/README.md) · [Plans](../plans/README.md)
