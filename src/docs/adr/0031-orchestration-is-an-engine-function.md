# 0031. Orchestration is an engine function, and the orchestrator stays on core

**Status:** Accepted · **Date:** 2026-10-19 (decided in the [platform plan](../../../ROADMAP.md), Phase 6 F39) ·
**Recorded:** 2026-10-19

## Context

Delegation exists twice today: Puls hands a task to a specialist (F21, F26, F30), and the orchestrator POC asks
louis-agent for fixes ([0012](../../../demos/louis-agent/docs/adr/0012-one-orchestrator-per-microservice.md)). Depth rules live in the API host, a child's
answer comes back whole and unfenced, one `AGENT_API_KEY` works both ways, and the orchestrator reads its results with
a regex. ADR 0012 left open whether the real orchestrator keeps core or moves to Anthropic's Tool Runner.

## Decision

- **Delegation is one function in the engine:** agents as tools, results typed from a C# record's schema and checked
  in code, one policy per turn tree (depth, limits, who may delegate to whom).
- **The orchestrator is an identity on it**, voorman, with its own voice, runbooks and fixer role.
- **The tier stays `LouisAgent.Core`**, which closes 0012's open question: the Tool Runner is Anthropic only (against
  [0002](0002-messages-api-tier-with-our-own-loop.md) and [0003](0003-provider-strategies.md)), and would lose the free
  local triage and the shared ledger. Louis answered *yes* (question 8, 2026-10-19).
- **MCP is for tools**; A2A comes later at the edge, as an adapter behind `IChildTransport`.
- **Credentials per peer and an allow-list** of who may delegate to whom (OWASP Agentic ASI03 and ASI07).
- **The engine keeps an asker current with the agents it asked** (amended 2026-12-09, F198). When someone else talks
  to an agent a chat asked, a visitor carrying on in the business's own window, the engine tells the asker once, at
  the start of its next turn, as a fact; the agent's words come only through `ReadAgentWork`. A rule in the asker's
  prompt didn't hold: Haiku 5.5 discounts instructions it read in a tool result, and an on-demand skill is one. So
  code holds what a prompt couldn't ([0080](0080-a-tool-when-it-improves-the-prompt.md)), as Claude Code's
  notifications and Microsoft Agent Framework's context providers keep a parent agent current with its children.

## Consequences

- Puls's delegation and voorman share one tested path.
- Each turn of a chat that asked an agent reads that agent's work from its server once, within the host's wait for a
  read, and a server that can't say leaves the asker as it was.
- What would reopen the tier: Phase 6 showing core's loop failing at something the Tool Runner does well that can't be
  fixed in core.

## Links

[Platform plan](../../../ROADMAP.md) (Phase 6) · [0012](../../../demos/louis-agent/docs/adr/0012-one-orchestrator-per-microservice.md) ·
[0021](0021-minions-one-task-one-tool.md) · [0027](0027-engine-identities-and-packs.md) ·
[0117](0117-one-address-for-every-agent-call.md) (amends the tools: one address for every agent call) ·
[0080](0080-a-tool-when-it-improves-the-prompt.md)

---
[Docs index](../README.md) · Related: [Architecture](../architecture/README.md) · [Plans](../plans/README.md)
