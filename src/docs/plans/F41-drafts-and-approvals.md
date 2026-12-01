# F41 Drafts and approvals

![F41 Drafts and approvals: each tool declares its effect, the host's policy reads it to run, ask or refuse, and an agent's proposal is a typed draft code checks](diagrams/F41-drafts-and-approvals-overview.svg)

> **Plan, approved; two of its three children done.** A parent with three children, each its own plan, branch, pull
> request, done-when and write-up. This page holds what every child keeps, Louis's picks, and the children. Each child's plan
> is written when it starts. F41.1 and F41.2 are done; their rows in the [work log](../work-log.md) are their
> record, and F41.2's rules are [ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md).

## Context

**What Louis asked.** "plan F41", on 2026-11-30, once F140 closed. F41 is the TODO's next row and the middle of the
roadmap's Phase 7, *checked and guarded*: "drafts validated in code and approved by a person, approval per risk from
each tool's declared effect". FX4 opened the phase; F42, safety and audit, follows F41 and reads what F41 builds.

**What is there today.** No tool says what it does to the world. A pack's toolset says only whether its tools may run
in parallel (`PackToolset.ParallelSafe`). The only approvals are `/approve` and `/reject`, which a person types to
keep or drop a skill the agent made (`UserCommands`). A budget that asks stops a visitor's chat and waits for the site's
owner in the admin (F7.3). The engine runs every tool through Microsoft.Extensions.AI's `FunctionInvokingChatClient`
(`ChatPipeline.UseFunctionInvocation`), on version 10.10.0. The packs hold about 104 tools, from the docs' four, all
reads, to git's 38, which read, change and push.

**What was read on 2026-11-30.**
- Microsoft.Extensions.AI 10.10.0's own documentation, in the package: `ApprovalRequiredAIFunction` marks a tool, and
  "it is the responsibility of the invoker to obtain that approval"; `FunctionInvokingChatClient` is that invoker, and
  surfaces a `ToolApprovalRequestContent` instead of calling the tool; `ToolApprovalResponseContent` answers it. The
  string `MEAI001` is in the assembly, so a part of it may still be marked experimental: F41.2 proves the API first.
  Microsoft's [tool approval](https://learn.microsoft.com/en-us/agent-framework/agents/tools/tool-approval) page shows
  the same wrapper. ADR 0030 already names these types for F41.
- OpenAI's Agents SDK, [human in the loop](https://openai.github.io/openai-agents-python/human_in_the_loop): a tool
  that needs approval pauses the run with interruptions, the caller approves or rejects, and the run resumes from its
  state; a rejection carries its own message.
- MCP's [tool annotations](https://blog.modelcontextprotocol.io/posts/2026-03-16-tool-annotations/): four hints,
  `readOnlyHint` (default false), `destructiveHint` (true), `idempotentHint` (false), `openWorldHint` (true); hints,
  never enforcement, and a client treats an untrusted server's as untrusted. The MCP SDK we use, 2.2.0, takes the four
  on `McpServerToolCreateOptions`.
- The roadmap's draft for the phase, [phase-7-checked-and-guarded.md](phase-7-checked-and-guarded.md), written before
  the packs left core: its idea holds, its file paths don't.

## Louis's picks

**2026-11-30, four cards.**
- **Three children**: each tool's effect, approval in the chat, typed drafts. No new admin page: `/approve` and
  `/reject` stay for skills, since the frontend is frozen except where core work needs it, and an approve card in the
  chat is what approvals need.
- **Per tool, MCP's four hints.** "A toolset is too broad a boundary." No declaration means destructive and open-world,
  stated in the docs and held by tests. Discovery reads the effect and attaches it to the tool's descriptor; the policy
  reads the descriptor, never the attribute. The same effect becomes the MCP annotations. Packs move one by one, each
  with its tests. "Don't let ParallelSafe imply read-only or harmless."
- **The person in the chat approves, and the host's policy says who may.** "The approval authority must be determined
  by the host's policy, not automatically assumed to be the chat participant." The coding agent's user may approve; a
  guesthouse's visitor chat refuses owner-controlled actions; an owner's queue waits for a real need. "An approval must
  be bound to the exact pending tool call, including its arguments," and "rejection must be returned to the agent as a
  rejection, not treated as a successful tool execution." The tool never runs before approval, "including through a
  parallel execution path."
- **Microsoft.Extensions.AI's approval types**, proved in isolation first: approval requests emitted without running
  the tool; a response resumes the original call; a rejection never runs it; a response matched to its call; several
  pending calls never approving one another; the history surviving the pause; cancellation and failure leaving no call
  hanging. "Don't suppress MEAI001 globally just to make the build green."

## The shape every child keeps

- **An effect is MCP's four hints**, one per tool, declared where the tool is written. A tool with no declaration is
  destructive and open-world. Parallel safety is a separate question and implies nothing about it.
- **The policy reads the effect from the tool's function**, the descriptor discovery made, and answers run, ask or
  refuse, per effect and per identity, set by the host.
- **An ask stops before the tool runs**, on every path, and the answer is bound to that call and its arguments. A
  rejection reaches the agent as a rejection.
- **What the agent proposes outside the workspace is a typed draft**, checked in code, every problem listed at once with
  the valid options, before a person approves it.

## Children

| Child | What | Done when |
|---|---|---|
| F41.1, done | Each tool declares its effect | Every tool of every pack and of core declares its effect; a tool without one reads as destructive and open-world; the function carries it, and the MCP server publishes it as annotations |
| F41.2, done | Approval per effect, in the chat | Its plan opens with the proof of Microsoft.Extensions.AI's approval types in isolation, the seven behaviours above, and stops there if they don't hold; then the host's policy, the stop before the tool, the chat's approve card, and the answer bound to the call |
| F41.3 | Typed drafts, checked in code | An agent's proposal outside the workspace is a typed draft code checks, listing every problem at once; which real draft comes first is its plan's first finding |

F41.2's plan is written after F41.1 closes, and its integration steps after its proof holds. F41.3's plan is written
after F41.2 closes.

## Verification

Each child's tests and its own done-when. Across the three: a tool with no declared effect is asked about, never run
quietly; no path runs a tool before its approval; a host can refuse an effect for an identity. A paid run only where a
child's plan names one, after Louis's word.

**Done when:** the three children are closed, and an agent in the coding demo asks before it pushes, a visitor's chat
on the sites refuses what an owner controls, and a draft with problems comes back with all of them at once.

## Concepts

Excessive agency, OWASP's LLM06:2025: an agent that can act should act only within what a person allowed. F41.1 is
tool design, skill 4, describing a tool's effect where it is written; F41.2 is human in the loop, skill 16; F41.3 is
structured outputs, skill 5, a draft as a typed value code can check. F42 reads the same effects for its audit log
(skill 15).

## Approved during the build

Nothing yet.

---
[Plans](README.md) · [Work log](../work-log.md) · Related: [ADR 0030](../adr/0030-build-or-adopt.md) · [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md)
