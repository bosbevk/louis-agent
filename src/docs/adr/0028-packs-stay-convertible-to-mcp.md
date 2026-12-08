# 0028. Packs stay convertible to MCP; MCP plugs in at the toolset

**Status:** Accepted · **Date:** 2026-10-19 (decided in the [platform plan](../../../ROADMAP.md)) ·
**Recorded:** 2026-10-19 · **Amended:** 2026-11-30 (F41.1, Louis's pick "Amend ADR 0028": every tool declares its
effect; then, from the review of PR #632, his pick "Reads hook-free, writes risky": the process sentence names code
the model or the workspace chooses, a git command that fires hooks among it; and with FX297, on his pick "Harden
the reads", the git reads turn off every program the repository could name; FX299, on his pick "Blank the drivers,
drop attr-source", does that for every attribute source by blanking the driver programs); 2026-12-08 (F42.3.2,
Louis's pick "Every method we describe": a tool method with no declaration is refused when its function is made)

## Context

Louis: "the rules must state then that this layer [should be convertible] to mcp quickly", and MCP only "if needed".
A business's own systems should plug in without our code, and our packs should be publishable to other agents. An
earlier draft listed an MCP server's tools when a session opened, which can't work: engines are cached per toolset
list (`AgentEngineFactory`), one engine holds one tool list (`ToolRegistry`), and `CreateTools` is synchronous
(`ToolsetDefinition`), so a list that changes after start would change open chats.

What the ModelContextProtocol 2.2.0 source says (read, not run): it uses the 2026-07-28 protocol revision by default,
probing with `server/discover` and falling back to `initialize` within a 5 s probe timeout; `serverInfo` is optional;
`list_changed` arrives only after `subscriptions/listen`, which the 2.2.0 client never opens; a listing carries
`ttlMs` and `cacheScope` hints; a server's list may vary with the authorization presented; annotations are untrusted
unless the server is trusted; clients should prefix tool names, and servers should return tools in a fixed order.

Considered: building `McpPack` now; async start and dispose on `IAgentPack`; `CreateTools` typed to `AITool`; listing
when a session opens; doing nothing.

## Decision

- **Every pack is kept shaped so it could be served as an MCP server, or replaced by one**, with little or no new
  code. Nothing is converted until a real need comes.
- **MCP plugs in at the toolset:** a configured server becomes a pack with one `ToolsetDefinition`, connected and listed
  when the host starts, before the catalogue is built. `list_changed`, `ttlMs` and `cacheScope` are ignored on purpose.
  An admin refresh may list the servers again for chats opened after it; an open chat's tools never change (F36 step
  9a, the plan's question 12).
- **A pack's tools** take plain data and return text, a failure as text with its reason; what they read from the
  session also arrives as a parameter; no description names an identity. A pack frames the outside data it returns,
  bounds its own output, keeps its guides as prose, reads its own settings and core's shared services, and names other
  packs instead of referencing them.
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
- **A server is pinned** by its version when it reports one, and always by a hash of the listed tools; an allowlisted
  tool missing from the list counts as drift. The `ReadOnly` hint comes from a tool's declared effect (`ToolEffect`),
  never from `ParallelSafe`.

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
- A server that is down when the host starts stays off until a refresh or a restart, with its reason shown.
- An orange pack's guide is configuration read once at start-up, which refines [0018](0018-built-in-prompts-embedded.md)
  for packs that are configuration.
- Someone else's code runs as their own MCP server, never as a DLL in our process (F37 cut).

## Links

[Platform plan](../../../ROADMAP.md) (Part 2, Phases 2 and 8) · [0027](0027-engine-identities-and-packs.md) ·
[0006](0006-toolsets-per-session.md) · [0008](0008-history-is-append-only.md)

---
[Docs index](../README.md) · Related: [Architecture](../architecture/README.md) · [Plans](../plans/README.md)
