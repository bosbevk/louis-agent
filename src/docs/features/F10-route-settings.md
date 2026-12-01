# F10 · Settings per route: thinking and tool rounds

> **Status:** planned · **Milestone:** M4 · **Depends on:** F1
>
> **Spec:** [Optimisation §E](../specs/RESPONSE_OPTIMISATION.md)
>
> **Settings:** a name in capitals here is a setting proposed before every setting became a key of its section; when
> the work starts, each becomes a key. Two are built: the chat's tool rounds are `Limits:Turns:ToolRounds`, and the
> thinking level is a model profile's `Thinking`.
>
> **In the work log:** **F10 Settings per role and per session** under *Later* ([work log](../work-log.md);
> [the platform plan](../../../ROADMAP.md)) · **Replaces:** the known limitation "10 tool rounds per message"

One set of settings serves very different work today: a quick chat, a 20-round fix and the orchestrator's triage. F10
lets each route have its own thinking level and tool-round limit, fixed per session, so caching isn't affected.
(Summaries get their own model in [F16](F16-summariser.md).)

## User stories

**F10-S1 — More tool rounds for tasks.** As an *operator*, I want API task sessions to allow more tool rounds per message,
so that a fix needs fewer "continue" round-trips.

*Given* a session created with `{ "profile": "task" }` (the orchestrator does this) *then* it uses
`AGENT_TASK_MAX_TOOL_ROUNDS` (default 30); chats keep `Limits:Turns:ToolRounds` (default 10). *Given* the benchmark
*then* "continue" messages per fix drop (from 2–3 today) and the fix rate holds.

**F10-S2 — Thinking per route.** As an *operator*, I want thinking set per route, so that classification-style work
doesn't pay for deep reasoning.

*Given* the orchestrator *then* its triage uses `ORCHESTRATOR_THINKING` (default `low`); louis-agent's chats and tasks
keep their profile's `Thinking`. *And* a session's thinking level never changes mid-session.

**F10-S3 — Moved to [F16 Summariser](F16-summariser.md)** (2026-10-11): the summary model is the summariser's own
setting (`SUMMARY_MODEL`), and F16 comes before F9.

**F10-S4 — Less custom code.** As a *developer*, I want to use the SDK's own thinking mode if it covers our needs, so that
`LlmClientFactory` keeps less provider-specific code.

*Given* the SDK's `AsIChatClient(..., AnthropicThinkingMode)` *then* check whether `Extended` replaces the repo's
fixed thinking-budget wrapper for pre-4.6 models; replace it if behaviour (budgets per level) matches, otherwise
record why not.

## Design

**Profiles.** `RouteProfile { MaxToolRounds, Thinking }` with two built-ins, `chat` and `task`. `POST /sessions` accepts
`profile`; ACP and CLI are `chat`; `LouisAgentClient` sends `task`.

**Per-profile pipelines.** `FunctionInvokingChatClient.MaximumIterationsPerRequest` is set per client instance, so
`AgentEngine` builds one pipeline per profile (lazily, cached by profile) instead of one; `StreamPromptAsync` /
`ProcessPromptAsync` take the profile. Thinking per profile is applied in `BeginTurn`.

**Room for more per-route settings.** [F17](../../../demos/louis-agent/docs/features/F17-orchestrator-agent.md) adds the
orchestrator's model and cache policy to its route, so `RouteProfile` should be easy to extend.

**Orchestrator.** Its own engine's `Thinking` from `ORCHESTRATOR_THINKING`.

## Implementation steps

1. **Settings:** the task's own tool rounds beside `Limits:Turns:ToolRounds`, `AGENT_TASK_MAX_TOOL_ROUNDS`, and
   `ORCHESTRATOR_THINKING`.
   *Test:* parsing and defaults.
2. **Per-profile pipelines.** *Test:* a scripted loop of 15 rounds stops at 10 under `chat` and completes under `task`.
3. **`POST /sessions` profile + `LouisAgentClient` sends `task`.** *Test:* tags/profile reach the session.
4. **Orchestrator thinking.** *Test:* triage requests carry the low reasoning effort (recording fake client).
5. **Thinking-mode spike** (S4): compare request bodies for each `Thinking` level with the wrapper vs the SDK mode;
   replace or document.
6. **Benchmark:** continues per fix, cost per fix, fix rate; record against M3.
7. **Docs:** SETUP, MODELS (thinking per route), AGENT_COMMUNICATION (`profile` on `POST /sessions`), CLAUDE.md known
   limitation 6 updated.

## Done when

Stories' criteria pass; tests added; suites pass. Benchmark: fewer continues per fix, fix rate unchanged, triage
cheaper; numbers recorded.

Then finish up (see [Finishing a feature](README.md#finishing-a-feature)): move **F10** to the work log, set *Status*
to done here and in the features table, and note it in the spec's implementation map.

---
[Features](README.md) · Previous: [F9 Bounded history](F09-context-management.md) · Next: [F11 Usage tab and reconciliation](F11-usage-tab-and-reconciliation.md)
