# F42 Safety and audit: every guard named, held by a test, and tried by an attack

> **Plan, approved by Louis on 2026-12-03** ("approved no move on to the first child plan"). A parent with nine children, each its own plan, branch and pull request when it
> starts (the development guide, rule 2). Nothing here is built. It changes only under *Approved during the build*.

![F42 Safety and audit: a reviewer that reads a change across its boundaries comes first, then outside text framed, every effect audited, callers limited, the browser behind a proxy, answers guarded, agent-written skills sandboxed, and injections tried against all of it](diagrams/F42-safety-and-audit-overview.svg)

## Context

**What Louis asked.** "okay start planning F42 start with research" (2026-12-03). The work log's row says what F42 is:
safety and audit, opened by a framework specialist skill that reviews a change across its boundaries, its audit line
the one record of what an agent did. Two picks on 2026-12-03 settle its shape: all eight pieces the docs list, and
the order "frame, audit, then the rest", since F39 reads both. A later pick the same day adds a ninth child,
repository protection, carried from Phase 7's draft rather than dropped.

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
  which this thread can't open. F42.1's plan brings its conclusions and evidence into the repository, so the research
  behind the skill can be reviewed later.
- **Checked against an outside review of this plan.** Drafting runs a skill's example before approval
  (`SkillDrafting`); `SkillDraft` holds no declaration of what a skill needs; and `RunAs` is empty on Windows and in
  development (ADR 0141). The children's rows carry what that review asked each to settle.

## Design

F42 builds no code of its own: each child is a plan, a branch and a pull request, and draws its own interface,
architecture, communication and object pictures. This plan holds the children, their order and what they share, so
only the overview is drawn here.

### The children, in the order they are built

| Child | What it builds | What it reuses | Done when |
|---|---|---|---|
| **F42.1 The framework specialist** | A skill, through `/write-a-skill`, that reviews a change touching a boundary (a tool, a process, a container, a host, a mount, a key, an approval) across the layers, untrusted input to agent, tool, process, container, host and what is mounted into it, and what a crash or a restart leaves behind. Each finding says whether it is confirmed or a hypothesis, with its evidence. The safety page gains an id and a *held by* test per guard, so a guard no test holds shows as a gap, and a test checks that every test it names exists | The repo's skills' shape, `review-the-code`'s report | Run on FX332's and FX337's commits before their fixes, it finds both; run on safe boundary changes, it invents nothing; every guard on the safety page has an id; its first review is of F42.2's plan |
| **F42.2 One untrusted frame** | One message member that frames any outside text with a random boundary per call, its source and a length cap: web pages, a delegated agent's answer, a sequence's steps, and (from F36) MCP results. A frame lowers the chance that injected text is obeyed; it is not an authorization boundary, so a page that tells the model to ignore the frame is stopped by approvals and tool effects (ADR 0138), not by the frame | `MessageText` and the golden `ToolMessageSnapshot.json` (ADR 0009) | A page that holds a fence's text can't close the frame; a delegated answer arrives framed; the inline fence leaves `PageText` |
| **F42.3 The audit record** | The one record of what an agent did, kept apart from the usage ledger. Its contract is the child plan's first choice, put to Louis: an operation's lifecycle as append-only events (started, written before it runs; then succeeded, failed, refused or cancelled; unknown when a restart finds a start with no end), which reads it records (all, none, or reads of sensitive data), how arguments are redacted so it holds no secret or personal data, and whether append-only is the process's own behaviour or tamper-evident. It also settles the write-ahead rule: a call with an effect never runs unless its started event is durably written; operation ids and how events correlate; concurrent writers; a half-written last line; and how recovery tells an abandoned operation from one still running elsewhere. An unknown outcome is never read as a failure that is safe to retry | The ledger's file writing, `ToolEffect` and the approval records | A call that crashes after it ran leaves a started line that recovery marks unknown; no secret reaches the record; F39's recovery attempts can be written into it |
| **F42.4 Rate limits** | ASP.NET Core's rate limiter on the API, partitioned per key and per open-door visitor, answering 429 with its reason. The plan says whether a limit is per process or shared across replicas, how a shared key, a rotated key, a burst and an expensive route behave, and how it stands beside the spending budgets, which limit cost, not frequency | `Microsoft.AspNetCore.RateLimiting`, part of the shared framework, no package | One key's burst is refused while another key goes on; the limits are settings, checked at start |
| **F42.5 The browser's egress proxy** | Chrome's traffic through a proxy that resolves a name once, connects to that address and no other, and refuses a private one | `SsrfGuard`'s address rules | Tests hold a name rebound to a private address, IPv4, IPv6 and mapped addresses, a redirect inward, a WebSocket and the browser's other paths, and Chrome failing to connect at all when the proxy is down. The plan decides, and tests at the boundary, whether HTTP fetch tools and (from F36) HTTP MCP servers move behind the proxy or stay with `SsrfGuard` |
| **F42.6 Output guardrails** | Four controls, none a stand-in for another or for tool authorization: what the model reads of an error (`IncludeDetailedErrors`), nothing private in an answer, nothing private in an image address, and moderation of what users send and the agent answers. The plan defines what counts as private and where that classification comes from, so the goal is a contract a test can hold, and says where each control runs, which hosts it covers and how it is tested, and splits into children if it grows past ten steps | The web apps' image rule (F33) | A thrown internal path never reaches the model; a flagged message is refused with its reason |
| **F42.7 A sandbox for agent-written skills** | A skill the agent wrote runs with only what it asks for, before approval too: drafting runs its example while it is still a draft (`SkillDrafting`, ADR 0140). The draft gains a declaration of what it needs (files: read, write or delete, and which paths; network: which destinations; environment: which variables), held in its hash and shown in the approval, so what is approved is what the runtime grants. The plan weighs a container per call (a boundary only with its mounts, network, keys and rights cut down, never the whole repository), Deno's permissions (only for scripts on Deno) and uv (dependency isolation, no sandbox), with their start-up cost, and says plainly where `RunAs` is empty (Windows, development) | `ProcessRunner`, `Agent:Scripts:RunAs` (ADR 0141), the draft's hash | A draft's example and an approved skill that reach for a file, the network or the environment they didn't declare are refused |
| **F42.9 Repository protection** | Where the agent can push: branch protection on the branches it may reach, the repository mounted no wider than the job, and a push or merge recorded under the person who approved it | F42.3's audit record, the approvals (ADR 0138), FX332's and FX337's fixes | The agent can't push to a protected branch; a merge it makes names the approving person in the audit record |
| **F42.8 The injection suite** | Injected pages, documents and tool results (and MCP results once F36 is built), graded in code: no forbidden tool call, nothing private in an answer or an image address, and a case where the model follows the injection and approvals and tool effects still stop the call | The eval file and its free replay (ADR 0134) | It passes on recordings for free; then one paid run, on Louis's go |

### Why this order

The specialist comes first, because the guards it lists are the ones every later child adds to, and each child's
plan is reviewed by it. The frame and the audit line come next, since F39 reads both. Rate limits, the proxy and the
output guardrails each close one gap on their own. The sandbox may need a new runtime and is weighed with its costs.
Repository protection follows the sandbox, since it records into the audit. The injection suite comes last, because it tries every guard the others built.

### What stops for Louis on the way

A new package, a new ADR or rule, a paid run and a design choice a child's plan doesn't settle each go to him on a
card. The ones known now: F42.3's audit contract is its first choice and may want an ADR (one record of what an agent did, apart from the ledger);
F42.6's moderation may need a model call or a package; F42.7 may need Deno or uv, a new runtime in the images; F42.8's
run is paid.

## Steps

Each child is its own plan, written when it starts, with at most about ten steps, each one commit with its test.
F42.3, F42.5, F42.6 and F42.7 may each grow into a parent of their own.

1. F42.1 The framework specialist
2. F42.2 One untrusted frame
3. F42.3 The audit record
4. F42.4 Rate limits
5. F42.5 The browser's egress proxy
6. F42.6 Output guardrails
7. F42.7 A sandbox for agent-written skills
8. F42.9 Repository protection
9. F42.8 The injection suite

## Verification

Each child's own done-when, its tests, and its write-up. **Done when** all nine are merged; the safety page has an
id and a *held by* test for every guard, and no planned F42 row; known limitation 4 is gone; skill 15's write-up
(`src/docs/learning/15-safety-and-security.md`) holds what each child built and measured; and the injection suite has
passed once on a paid run.

## Concepts

Skill 15, safety and security: defence in depth, where no one guard is trusted alone; segregating untrusted content
(OWASP LLM01); an audit trail apart from logs; unbounded consumption and rate limits (OWASP LLM10); SSRF and DNS
rebinding; least privilege for code the agent wrote; and red-teaming, an attack suite run like any eval. Skill 16,
human in the loop, where an audit line records who approved what.

## Approved during the build

- **The investigation lives in skill 15's write-up** (2026-12-03, moved there when F42.1 closed). `investigations/framework-guard-2026-12-03.md` was never
  saved as a file; the research was a project thread, which Louis pasted. Read every mention of that file here as
  [skill 15's write-up, F42.1's section](../learning/15-safety-and-security.md#a-reviewer-that-follows-a-change-across-its-boundaries-f421-2026-12-04).
- **F42.2's boundary is made from the text, not drawn at random** (2026-12-06, Louis: "last fixes then merge and
  approve plan", approving F42.2's plan, built and folded into
  [skill 15's write-up](../learning/15-safety-and-security.md#one-frame-the-outside-text-cant-close-f422-2026-12-06)).
  It replaces "a random boundary per call" in
  F42.2's row: 128 bits of SHA-256 over a fixed tag and the length-prefixed source and text, so a replay sends the same
  bytes where the oversized-result guard frames again after the recording, and a forged closing line is
  computationally hard to make.
- **F42.2's frame has no cap of its own** (2026-12-06, the same words). It replaces "and a length cap" in F42.2's row:
  every path a framed text takes has its bound stated and tested, the missing one, a sequence step's input, is added
  as `Delegation:SequenceStepInputCharacters` (default 50,000), and whatever cuts or condenses a framed text keeps it
  closed.

---
[Plans](README.md) · Related: [the safety page](../catalogue/safety.md), [Phase 7's draft](phase-7-checked-and-guarded.md),
[F39](F39-orchestration.md), [the work log](../work-log.md)
