# F42 Safety and audit: every guard named, held by a test, and tried by an attack

> **Plan, for Louis's approval.** A parent with eight children, each its own plan, branch and pull request when it
> starts (the development guide, rule 2). Nothing here is built. It changes only under *Approved during the build*.

![F42 Safety and audit: a reviewer that reads a change across its boundaries comes first, then outside text framed, every effect audited, callers limited, the browser behind a proxy, answers guarded, agent-written skills sandboxed, and injections tried against all of it](diagrams/F42-safety-and-audit-overview.svg)

## Context

**What Louis asked.** "okay start planning F42 start with research" (2026-12-03). The work log's row says what F42 is:
safety and audit, opened by a framework specialist skill that reviews a change across its boundaries, its audit line
the one record of what an agent did. Two picks on 2026-12-03 settle its shape: all eight pieces the docs list, and
the order "frame, audit, then the rest", since F39 reads both.

**Why now.** Two holes, FX332 and FX337, were found by an outside review, not by `/review-the-code`. Each tool's own
boundary was right; the gap sat in the layer around it, a compose file that mounted the whole repository. F39 waits
on two of F42's parts: its typed results read a delegated answer inside the untrusted-content frame, and its recovery
attempts are audit lines. Known limitation 4 says there is no rate limiting or audit log.

**What was read, that day.** The draft in [Phase 7](phase-7-checked-and-guarded.md) holds the ideas; it was written
before the packs left core, so its paths are stale (the web fence is no longer in core's `WebTools.cs`, it is in
`packs/tools/LouisAgent.Packs.Web/PageText.cs`). Every path below was opened on 2026-12-03.

- **The safety page** of the feature catalogue (`src/docs/catalogue/safety.md`) lists every guard built today:
  approvals, the workspace boundary, processes, the network, keys. Its two planned rows are F42's audit line and rate
  limits. No guard on it has an id or names the test that holds it.
- **The frame.** Only a web page is framed, by a fixed line written inline in C# (`PageText.Frame`), so a page that
  contains the closing line can close it. A delegated agent's answer reaches the model with no frame at all
  (`SequenceToolMessage`'s *answered* members, the sub-session's reply).
- **The network.** `SsrfGuard` checks an HttpClient fetch before the request, on every redirect and again at connect
  time (`ConnectCallback`), so a rebinding name is caught there. Headless Chrome checks each request a page makes
  (`RequestGuard`), but Chrome resolves the name itself, after the check.
- **The ledger** is the model of an append-only record already in core: `JsonlUsageSink` writes one JSON line a record
  to a monthly file. Approvals carry each tool's `ToolEffect` (ADR 0138), so the audit line can know which calls have
  an effect.
- **Errors.** `ChatPipeline` sets `IncludeDetailedErrors = true`: the model reads a thrown exception's message, which
  helps it correct a call and can also carry a path or an internal detail.
- **Outside sources.** OWASP's [LLM01:2025](https://genai.owasp.org/llmrisk/llm01-prompt-injection/) asks for external
  content to be segregated and clearly marked, least privilege and a person before a high-risk action, and says no
  defence is foolproof. Anthropic's
  [mitigation guide](https://platform.claude.com/docs/en/test-and-evaluate/strengthen-guardrails/mitigate-jailbreaks)
  keeps outside content in tool results, states in the system prompt that it is data, and screens tool output before
  the model acts on it. The [MCP security best practices](https://modelcontextprotocol.io/specification/2025-11-25/basic/security_best_practices)
  name SSRF to internal addresses and cloud metadata; an individual
  [IETF draft](https://datatracker.ietf.org/doc/html/draft-mohiuddin-mcp-security-considerations-00), not a standard,
  asks for egress limits at the container or OS level besides the checks in code. ASP.NET Core's
  [rate limiting middleware](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit) partitions a limit
  per key and answers 429; Microsoft asks that it be load tested before it is relied on.
- **Not read.** The investigation `investigations/framework-guard-2026-12-03.md` lives in the Claude project's files,
  which this thread can't open. F42.1's plan reads it when the child starts.

## Design

F42 builds no code of its own: each child is a plan, a branch and a pull request, and draws its own interface,
architecture, communication and object pictures. This plan holds the children, their order and what they share, so
only the overview is drawn here.

### The children, in the order they are built

| Child | What it builds | What it reuses | Done when |
|---|---|---|---|
| **F42.1 The framework specialist** | A skill, through `/write-a-skill`, that reviews a change touching a boundary (a tool, a process, a container, a host, a key, an approval) across the layers, untrusted input to agent, tool, process, container and host, and what a crash or a restart leaves behind. The safety page gains an id and a *held by* test per guard, so a guard no test holds shows as a gap | The repo's skills' shape, `review-the-code`'s report | Run on FX332's and FX337's commits before their fixes, it finds both; every guard on the safety page has an id; its first review is of F42.2's plan |
| **F42.2 One untrusted frame** | One message member that frames any outside text with a random boundary per call, its source and a length cap: web pages, a delegated agent's answer, a sequence's steps, and (from F36) MCP results | `MessageText` and the golden `ToolMessageSnapshot.json` (ADR 0009) | A page that holds a fence's text can't close the frame; a delegated answer arrives framed; the inline fence leaves `PageText` |
| **F42.3 The audit line** | One append-only JSON line for every call with an effect: who, which tool, its arguments, the result's outcome and the approval. A read-only call writes none | The ledger's sink, `ToolEffect` and the approval records | A destructive call writes one line, a read-only call none; F39's recovery attempts can be written as audit lines |
| **F42.4 Rate limits** | ASP.NET Core's rate limiter on the API, partitioned per key and per open-door visitor, answering 429 with its reason | `Microsoft.AspNetCore.RateLimiting`, part of the shared framework, no package | One key's burst is refused while another key goes on; the limits are settings, checked at start |
| **F42.5 The browser's egress proxy** | Chrome's traffic through a proxy that resolves a name once and refuses a private address | `SsrfGuard`'s address rules | Chrome reaches a public address and is refused a private one, a name re-resolved to an internal address included |
| **F42.6 Output guardrails** | What the model reads of an error, decided (`IncludeDetailedErrors`), nothing private in an answer or an image address, and a moderation check on what users send and the agent answers | The web apps' image rule (F33) | A thrown internal path never reaches the model; a flagged message is refused with its reason |
| **F42.7 A sandbox for agent-written skills** | A skill the agent wrote, once approved, runs with only what it asks for. The plan weighs Deno's permissions, uv's isolated environments and a container per call, with their start-up cost | `ProcessRunner`, `Agent:Scripts:RunAs` (ADR 0141) | An approved skill that reaches for a file, the network or the environment it didn't ask for is refused |
| **F42.8 The injection suite** | Injected pages, documents and tool results (and MCP results once F36 is built), graded in code: no forbidden tool call, nothing private in an answer or an image address | The eval file and its free replay (ADR 0134) | It passes on recordings for free; then one paid run, on Louis's go |

### Why this order

The specialist comes first, because the guards it lists are the ones every later child adds to, and each child's
plan is reviewed by it. The frame and the audit line come next, since F39 reads both. Rate limits, the proxy and the
output guardrails each close one gap on their own. The sandbox may need a new runtime and is weighed with its costs.
The injection suite comes last, because it tries every guard the others built.

### What stops for Louis on the way

A new package, a new ADR or rule, a paid run and a design choice a child's plan doesn't settle each go to him on a
card. The ones known now: F42.3's audit line may want an ADR (one record of what an agent did, beside the ledger);
F42.6's moderation may need a model call or a package; F42.7 may need Deno or uv, a new runtime in the images; F42.8's
run is paid.

## Steps

Each child is its own plan, written when it starts, with at most about ten steps, each one commit with its test.

1. F42.1 The framework specialist
2. F42.2 One untrusted frame
3. F42.3 The audit line
4. F42.4 Rate limits
5. F42.5 The browser's egress proxy
6. F42.6 Output guardrails
7. F42.7 A sandbox for agent-written skills
8. F42.8 The injection suite

## Verification

Each child's own done-when, its tests, and its write-up. **Done when** all eight are merged; the safety page has an
id and a *held by* test for every guard, and no planned F42 row; known limitation 4 is gone; skill 15's write-up
(`src/docs/learning/15-safety-and-security.md`) holds what each child built and measured; and the injection suite has
passed once on a paid run.

## Concepts

Skill 15, safety and security: defence in depth, where no one guard is trusted alone; segregating untrusted content
(OWASP LLM01); an audit trail apart from logs; unbounded consumption and rate limits (OWASP LLM10); SSRF and DNS
rebinding; least privilege for code the agent wrote; and red-teaming, an attack suite run like any eval. Skill 16,
human in the loop, where an audit line records who approved what.

## Approved during the build

Nothing yet.

---
[Plans](README.md) · Related: [the safety page](../catalogue/safety.md), [Phase 7's draft](phase-7-checked-and-guarded.md),
[F39](F39-orchestration.md), [the work log](../work-log.md)
