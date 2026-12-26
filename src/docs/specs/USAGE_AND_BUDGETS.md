# Spec: Usage, Estimates and Budgets

**Status:** in progress (F1, F2 done) · **Date:** 2026-10-07 · **Builds on:** [Response optimisation](RESPONSE_OPTIMISATION.md) §A (measuring usage)

## Implementation

Built as features in [docs/features/](../features/README.md); each planned one has its
GitHub issue. When a feature is done, mark it here too.

| Section | Feature | Status |
|---|---|---|
| §4.1, §4.3 Recording | [F1 Usage ledger](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/features/F01-usage-ledger.md) | **done** (2026-10-10): `input` is uncached input (the adapter's count minus cache reads and writes); `reasoning` is null on Claude; triage records are tied to their run, not to a task |
| §4.2 Prices | [F2 Prices and cost](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/features/F02-prices-and-cost.md) | **done** (2026-10-10): `config/prices.json` is tracked; a `long_prompt` tier (Haiku 5.5); also served at the API's `GET /v1/prices` and read with `Agent:PricesUrl` |
| §7.2–7.4 Showing it (and the stream in §7.1) | [F3 Show usage](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/features/F03-usage-display.md) | **done** (2026-10-11): the stream's `usage` is Claude's four token fields summed over the turn, plus `requests`, `cost`, `currency` and `unpriced`, also on `error` (FX6); every view totals with `UsageReport.Total`, and the short demo's comms log equals its ledger exactly ($0.252605); Rider's chat line is opt-in (`Agent:UsageInChat`); the web line shows cache writes on their own |
| §4.2, §7 Costs in another currency | [F14 Display currency](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/features/F14-display-currency.md) | **done** (2026-10-11): shown in the PC's region's currency (`Agent:HostCulture`) at a dated rate (Frankfurter, mapped into our `rates.json`; `config/rates.json` as the fallback; `GET /v1/rates`), with the rate and the USD charged beside converted totals; the ledger and the jsonl files stay in USD |
| §4 Recording: the prompt's hash, a replayed answer | [F18 Evals in C#](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/features/F18-evaluation.md) | **done** (2026-10-29): `prompt_hash` on every row; an eval's replayed answer is a row with `cache_hit` and a known cost of 0, never blank (the first v2 replays: $0, every request a hit) |
| §5 Estimates | [F6 Estimates](../features/F06-estimates.md) | planned |
| §6 Budgets | [LouisAgent.Api.Budgets](../projects/LouisAgent.Api.Budgets.md) (account-limit refusals: F8, done, [write-up](../learning/14-reliability.md)) | **F7 done** (2026-11-29). F7.1: budgets set on each site's admin page, kept with the chats; F7.2: checked before every model request against a running total of what was spent, a warning in the visitor's chat, a stop with `budget_error`, an eval run stopped, the judge's requests counted; F7.3: a budget that asks, the owner's own chat going on at a tap and a visitor's waiting for the owner's approval on the admin page, with `budget_ask_error`. The build differs from §6 as it says there |
| §7.1–7.2 Usage tab and API, §4.4 Reconciliation | [F11 Usage tab and reconciliation](../features/F11-usage-tab-and-reconciliation.md) | planned |

## 1. Goal

Make spending on the model **visible, predictable and capped**:

1. **Record** what every request, turn, session, fix and run actually used and cost, in one durable ledger.
2. **Estimate** what something will cost *before* it runs: a chat turn, an orchestrator run, a build-mode service.
3. **Budget**: set limits per session, per run and per day/month, warn as they are approached, and stop or pause
   cleanly when one is reached — instead of failing halfway through, as the demo did when the account's credit and
   then its monthly usage limit ran out.
4. **Show** all of it where people already look: the web app, the CLI, the API, the comms log, the demo script.

Out of scope: billing users, and anything that changes *how much* a request costs (that is the optimisation spec).

## 2. What exists today

**Recorded (F1, F2).** Every model request is one line in the usage ledger (§4.1), priced from `config/prices.json`
(§4.2), and tagged with its task and run (§4.3). The M1 baseline is in
[BENCHMARKS.md at `pre-cl10`](https://github.com/bosbevk/louis-agent/blob/pre-cl10/docs/BENCHMARKS.md).

**Shown (F3).** A usage line after every answer (the CLI on the screen in its colour chat and on stderr otherwise, the
web app with the chat's total, Rider with `Agent:UsageInChat` on), `/usage` in every host, `usage` on the API's `message_delta` (Claude's four token fields,
summed over the turn, plus `requests`, `cost`, `currency`, `unpriced`) and on `error` when a request had returned, and
cost per reply, per error and per run in the orchestrator's comms log, which equals the ledger's total for the run. A
usage tab and API over the whole ledger are F11.

The only limit is the Anthropic account's own: a credit balance and a monthly spend limit, set in the Anthropic
Console. When either is hit, every request fails with a 400 ("credit balance is too low" / "reached your specified API
usage limits") and the orchestrator marks each remaining error as failed. `-Resume` recovers afterwards, but nothing
warned beforehand. Our own budgets now stop a chat or an eval run before the account does (F7.1, F7.2, §6); there
are no estimates yet (F6).

## 3. Concepts

| Term | Meaning |
|---|---|
| **Usage record** | One model request: tokens in four kinds (input, cache write, cache read, output) plus reasoning, with who and what it was for |
| **Price table** | Per-model prices per million tokens for those four kinds; configuration, never code |
| **Cost** | Usage × price, computed when recorded and stored with the record (prices change; the record keeps what it cost then) |
| **Scope** | What usage is grouped by: request → turn → session → task (a fix or build) → run → day / month; plus host, model, service |
| **Estimate** | A predicted range (low–high) of tokens and cost for something not yet run, with how it was worked out |
| **Budget** | A limit on a scope and period (tokens or money), with warning thresholds and an action when reached |

## 4. Recording: the usage ledger

### 4.1 The record

`UsageRecordingChatClient`, a middleware inside the engine's tool loop, writes one record per model request (including
the separate summarisation calls), streaming or not. `PricingUsageSink` adds the cost, and `JsonlUsageSink` appends it to
`{Agent:LogDirectory}/usage-YYYY-MM.jsonl`: one JSON line, no prompt text, no tool output. Without `Agent:LogDirectory` the ledger
is off, with a warning.

```json
{
  "at": "2026-10-07T09:14:03.512Z",
  "host": "api",                      // cli | acp | api | orchestrator
  "session": "sess_2b84e43a…",
  "turn": 1,                          // user message number in the session
  "round": 7,                         // model request number within the turn
  "purpose": "turn",                  // turn | continue | summary | compaction | triage | sub_session (a roll-up, below)
  "task": "fix:e8b0b572223d",         // set by the caller via the API (see 4.3); null for chats
  "run": "demo-2026-10-07T08:51",     // orchestrator run id; null otherwise
  "service": "order-service",
  "model": "claude-haiku-4-5-20251001",
  "tokens": { "input": 1840, "cache_write": 26110, "cache_read": 0, "output": 412, "reasoning": 210 },
  "cost": { "currency": "USD", "amount": 0.0365, "price_table": "2026-10-01" },  // 1,840×$1 + 26,110×$1.25 + 412×$5 per M
  "duration_ms": 3120,
  "stop": "tool_use",                 // the finish reason; "cancelled" (stopped or timed out) or "failed" (broke off)
  "most": { "input": 61200, "cache_write": null, "cache_read": null, "output": 8000, "reasoning": null, "cache_write_1h": null },  // only on a request that ended early (below); absent otherwise
  "prompt_hash": "3f9c0a1b…",         // the system prompt and tools, F18 step 4c; 64 lowercase hex characters
  "cache_hit": true,                  // only on a replayed answer, F18 step 4e; absent otherwise
  "visitor": "9d2e41c7…"              // only on a visitor's request, F7.1; absent otherwise
}
```

Token counts come from `UsageDetails`: `cache_read` = `CachedInputTokenCount`, `cache_write` =
`AdditionalCounts["CacheCreationInputTokens"]`, `output` = `OutputTokenCount`, `reasoning` = `ReasoningTokenCount`.
The four kinds don't overlap: the Anthropic adapter's `InputTokenCount` is the whole prompt, so `input` =
`InputTokenCount − cache_read − cache_write` (measured; see the optimisation spec's *What the Anthropic adapter
reports*). Reasoning (thinking) tokens are part of the output count and billed as output; they are recorded separately
only to show how much of the output was thinking. The Anthropic adapter doesn't report them, so `reasoning` is `null`
there. Providers that report nothing (some Ollama models) record counts as `null`, never as 0.

A request that ended early: one that was stopped or timed out is recorded as `cancelled`, and an answer that broke off
after its first words as `failed`. A provider that refuses before any words leaves no line. Unless the usage had
already come, such a line has `null` tokens and cost, and `most`, the most tokens the request can have used: a bound,
never a count. The reply counts at the longest it was allowed. The prompt counts as the provider counted it, where it
had (Claude does as its stream opens), else as the bytes that were sent, since a token is one byte or more. A picture
adds the most tokens a model makes of one, a request with tools adds the provider's own words about them, and a prompt
with a PDF, or a file sent by its address or id, counts as the largest prompt a model takes. A turn stopped before its
request went out has no bound, because it used nothing.

The prompt's hash (F18 step 4c): `prompt_hash` is a SHA-256 over the leading system messages,
`ChatOptions.Instructions` and the tools in the order sent (each one's name, description and JSON schema), written as
compact UTF-8 JSON. The conversation after the prompt, the model and the settings (temperature, output limit,
thinking) are not hashed, so two runs whose rows differ only in `prompt_hash` are an A/B comparison of a prompt
change. It is taken in `UsageRecordingChatClient` when the request starts, before any provider strategy, so the same
prompt hashes the same on every provider, and every round of a turn carries the same one. A cancelled request has its
hash too; a sub-session roll-up has none (it is no request of its own) and its line is unchanged. Rows written before
2026-10-25 read back as null: unknown, never `""`. The encoding is pinned by a test: changing it changes every hash.

A replayed answer (F18 step 4e): when an eval replays a recording's model answers, the request is still a row, with
`cache_hit: true` (written only then; every other line is unchanged). Its tokens are known zeros (`0`, never `null`,
and never the recorded counts) and its cost is a known `0` in the table's currency and `as_of`, even for a model the
table doesn't price (`CostCalculator`), so a replay's total is $0 and a ledger reading adds a hit up like any other
row (ADR 0007). Rows written before step 4e read back with `cache_hit` null.

A visitor's request (F7.1): a request in a session the open door let in carries `visitor`, who the visitor is for the
day, when the host sets `Api:Door:VisitorSalt`. It is an HMAC-SHA256 of their address and the UTC day, keyed by the salt, as 64
lowercase hex characters, never the address, so one visitor's day adds up and the next day starts a new tag. Every
other row is unchanged.

The file is append-only and rotates monthly (`usage-2026-10.jsonl`, by UTC month); it is the source for every total
below. Several processes can append to it at once (the API and the orchestrator share one in the demo). Sessions are
in memory, but the ledger is not: totals survive restarts.

A sub-session's roll-up (F5): when a turn asks another agent (`AskAgent`), each reply of that agent adds one row with
`purpose: "sub_session"`, `round: 0`, `stop: "sub_session"`, `model: "sub-session:{peer}"`, the parent's host, session
and turn, the child's four token counts and charged cost, and a `requests` field saying how many model requests it
stands for (`requests` is written on these rows only). It is written to the parent's ledger *and* added to the parent
turn's in-memory records, so the usage line, the chat total, `/usage` and `GET /v1/sessions/{id}` count the
specialist's work, weighted by `requests`. The specialist's own rows are in the ledger it ran on (the same file when
peers share `Agent:LogDirectory`, as Puls and its specialist do), linked by `parent`, so **ledger reports list roll-ups
without totalling them** (`usage-probe --ledger`, `--cache-gaps`): a turn counts its roll-up, a ledger counts the
requests. The row stays so a session's full cost, delegation included, can be read back later (credits,
reconciliation). Two limits: the child's `unpriced` count isn't carried, since a row has one cost or none, so a
specialist with some unpriced requests looks priced in the parent (its own rows still say which); and a reply that
times out before its usage event rolls up nothing, though the specialist was charged for what it had done (again, its
own rows have it). Where the specialist ran on this instance, its requests still count toward the limits of the chats
above it (§6.2).

### 4.2 Prices

A price table in `config/prices.json`, **tracked** (prices aren't secret, so every clone and container prices the same
way; a host names it in `Agent:PricesFile`). A host can also fetch it over HTTP with `Agent:PricesUrl`, e.g. from LouisAgent.Api's
public `GET /v1/prices`, so several hosts price with one table; if the URL can't be reached at start-up it falls back to the
file. Comments are allowed in the file:

```json
{
  "as_of": "2026-10-10",
  "currency": "USD",
  "models": {
    "claude-haiku-5-5": {
      "input": 0.10, "output": 0.50, "cache_read": 0.01, "cache_write_5m": 0.125, "cache_write_1h": 0.20,
      "long_prompt": { "above_tokens": 100000, "input": 0.50, "output": 2.50, "cache_read": 0.05, "cache_write_5m": 0.625, "cache_write_1h": 1.00 }
    },
    "claude-haiku-4-5": { "input": 1.00, "output": 5.00, "cache_read": 0.10, "cache_write_5m": 1.25, "cache_write_1h": 2.00 }
  }
}
```

Prices are per million tokens and are matched by the longest model prefix (`claude-haiku-4-5` also matches
`claude-haiku-4-5-20251001`). **Copy them from Anthropic's pricing page** and update `as_of` when they change. A
`long_prompt` tier prices the whole request once its prompt (input + cache reads + cache writes) is over `above_tokens`
(Claude Haiku 5.5: 5× above 100,000). Every price must be given: a missing or negative one stops the host rather than
read as free. Local models (Ollama) are priced at 0 on purpose; a model without a price records tokens with
`cost: null`, and every view says "price unknown" instead of showing $0.

### 4.3 Attributing usage to tasks

A session can be tagged so its usage rolls up to a task and a run:

`POST /v1/sessions` accepts optional `{ "task": "fix:<error id>", "run": "<run id>", "service": "<name>" }`; the
orchestrator sets them for every fix (and build, in the build-mode POC). The orchestrator's own triage requests are
recorded with `host: "orchestrator"`, `purpose: "triage"`, session `triage_{error id}` and the same run id (no task),
so a run's total includes both agents.

### 4.4 Reconciling with the real bill (optional)

The ledger is computed from the API's reported tokens and the configured prices, so it should match the bill closely
but is not the bill. Where an **Admin API key** exists (organisation accounts only — not available to individual
accounts), a daily job reads Anthropic's Usage and Cost reports (`GET /v1/organizations/usage_report/messages`,
`GET /v1/organizations/cost_report`; report reads, no tokens used) and records the difference per day and model. A
difference above 5% is flagged: usually a missing price, a wrong model prefix, or other software sharing the API key.
Recommend a separate API key or workspace for louis-agent so the reports are attributable.

## 5. Estimates

Every estimate is a **range with its basis**, e.g. *"≈ $0.40–0.90 (10 fixes × $0.04–0.09, median of the last 20
fixes)"* — never a single figure presented as certain.

### 5.1 How

| Basis | Used when | How |
|---|---|---|
| **History** (preferred) | The ledger has ≥ 5 similar tasks (same task kind, model, toolset) | Low–high = 25th–75th percentile of their cost; the median is the headline |
| **Model** (fallback) | No or too little history | `rounds × (prefix + avg history) × price`, with the prefix measured from the last request (or counted with the provider's token-counting endpoint) and cache effects applied: first round at write price, later rounds at read price |
| **Calibration** | After every run | Compare each task's estimate with its actual; show the error in the run summary; the history basis improves itself as the ledger grows |

Defaults for the model-based estimate come from the M1 baseline on Claude Haiku 5.5 (8–16 requests per fix, 11.4 on
average; a ~48,000-token prefix; see
[BENCHMARKS.md at `pre-cl10`](https://github.com/bosbevk/louis-agent/blob/pre-cl10/docs/BENCHMARKS.md)) until history replaces them.

### 5.2 Where estimates appear

| Where | What it shows |
|---|---|
| `run-demo.ps1` (and the build-mode script) | Before starting: "13 errors · ~10 likely fixes · estimated $X–$Y · budget remaining $Z" and, if the estimate's high end exceeds what's left in a budget, asks to continue |
| Orchestrator, before each fix | Its estimate for that fix against the run budget left; skips (and reports) a fix it can't afford instead of starting it |
| Build mode | Per method and total, before building; per method in the plan the human approves |
| Web app / CLI, while a reply streams | Running cost of the current turn; no up-front estimate for chat (too variable) |

## 6. Budgets

### 6.1 Definition

A budget is set on a site's admin budgets page, and kept with the chats (MongoDB when the API keeps its chats there,
in memory otherwise). It names who it is for (everyone, the visitors, or each visitor), what it covers (each chat,
each task, each run, a day or a month, in UTC), a limit in US dollars, the fractions it warns at, and what it does at
the limit (`warn`, `ask` or `stop`). A budget for each visitor covers a day. Several budgets can apply at once: every
one that covers the request is read, and the first at its limit, by id, stops it.

What was built differs from the first draft of this section. Budgets aren't a `config/budgets.json` file, and a limit
is in money only: there's no token limit and no narrowing by host, model or service. A budget is checked against
what counts toward it so far (§6.2), not against the next request's estimated cost, and a request is counted only when
it ends. So a budget is a best-effort limit, as a provider's own spend limits are: every request in flight together,
several chats under a shared budget or a turn's parallel tool calls, passes the check, and the overshoot can be what
they all cost. A hard limit, reserving each request's estimated cost before it is sent and settling after, is planned
(F183). `warn` at the limit says so and carries on; `stop` sends nothing
more; `ask` stops too, with `budget_ask_error`, and asks the person who pays whether to go on: the owner's own chat
goes on at a tap, one more of the limit each time, and a visitor's waits for the owner's approval on the admin page
(F7.3).

A request that's already been sent is never cut off mid-answer.

### 6.2 Enforcement points

| Where | Check | When over budget |
|---|---|---|
| Core's chat pipeline, before every model request (each tool round, summary and tool's model call) | every budget that covers the turn, on the check a host puts on the turn's scope: a chat's, a task's, a run's, a visitor's day's, the visitors' or everyone's day or month | Sends nothing and ends the turn: the API sends an `error` event of type `budget_error` in its own words, which say when a day's or a month's budget opens again; a warning passed on the way reaches the visitor's chat as a `budget_warning` event when it is theirs, and the admin's log always. A host with no check, the CLI or Rider, is never stopped |
| An eval run, its agent's turns and its judge's requests | the same check, on the grading scope too | Stops the run as could-not-finish, naming the budget, keeping what was graded |
| Orchestrator, before each fix (and each build) | run, task estimate, day, month | Planned: doesn't start the task; records the error as **deferred: budget** (with F6's estimates) |
| Orchestrator, on an account-limit refusal from the provider (credit / usage limit) | — | Stops the whole run at the first such error instead of failing each remaining one; tells the person which limit, and that `-Resume` continues |

A budget reads a running total kept beside the ledger, read once from the month's file at start-up: by chat, run,
task, visitor's day, the visitors' day and month, the day and the month. The total gives two readings. `Spent` is what
is known to be spent, and it is every amount a person reads. `TowardLimit` is what the check holds its stops, warnings
and asks by: the known costs, and each answer that ended early at its highest price, worked out from the line's `most`,
live and after a restart alike. So a budget can stop a chat whose known spending is still under its limit. A request on
a model with no price adds nothing to either.

A subagent's request is counted once. In `Spent` it counts toward its own chat alone, its parent's roll-up row carrying
it to the rest. In `TowardLimit` it counts toward its own chat and each one above it as it is made, so a subagent that
is stopped counts too, and its roll-up adds only what wasn't counted yet. A subagent on another instance counts here
only by its roll-up.

### 6.3 Relationship to the provider's own limits

The Anthropic Console's credit balance and spend limits remain the **hard backstop**; louis-agent's budgets are the
**earlier, finer-grained** limits that stop work before the account does. Keep the Console's monthly limit above the
sum of louis-agent's monthly budgets.

Some newer Claude models also accept an advisory per-task token budget in the request itself (so the model paces
itself). Claude Haiku 5.5, the default, supports it as a beta (`task-budgets-2026-03-13` header, `task_budget` in
`output_config`, at least 20,000 tokens); Claude Haiku 4.5 doesn't. Where the configured model supports it, the task
budget can be passed through as a hint — it never replaces the checks above.

## 7. Showing it

### 7.1 API

| Endpoint | Returns |
|---|---|
| `GET /v1/usage?from=&to=&group_by=day,model,host,service,session,task,run` | Totals per group: tokens by kind, cost, request count, cache-hit rate |
| `GET /v1/usage/sessions/{id}` | The session's turns with tokens and cost per turn |
| `GET /v1/budgets` | Each budget: limit, used, remaining, period end, status (`ok` / `warning` / `reached`) |
| `POST /v1/estimates` | `{ "kind": "fix" \| "build" \| "run", "count": n, "service": "…" }` → low / median / high, with the basis |
| SSE `message_delta` | Adds `usage` (tokens and cost for the turn so far) — Claude's own event shape carries it |

Same `Api:ApiKey` rules as the other endpoints.

### 7.2 Web app

**Chat.** A small line under each answer — `1.9k in · 26k cached · 412 out · $0.004` — and the chat's total in the header;
a budget bar appears when a session budget exists, and turns amber at a warning threshold.

Usage tab (new, beside Branches): today / this month, by model, host and service; the most expensive sessions and
tasks; cache-hit rate; budgets with used / remaining and their status; links from a task to its comms log.

**Ask action.** When a budget's action is `ask`, the reply ends with "Budget reached ($0.50 for this chat). Continue with
another $0.50?" and buttons, instead of an error.

### 7.3 CLI and Rider

CLI: one line after each answer (`turn: 3 requests · 31k tokens (26k cached) · $0.006 · chat total $0.04`), and
`/usage` and `/budget` commands that answer locally. Rider (ACP): the same one-line summary as a final
`agent_message_chunk` when enabled (`Agent:UsageInChat` on), since Rider has no dedicated usage UI.

### 7.4 Orchestrator and demo

**Comms log.** Tokens and cost per message and per fix (louis-agent and the orchestrator's own triage shown separately),
the estimate next to the actual, and run totals plus budget status in the run summary.

**`fixes.jsonl` / `decisions.jsonl`.** Tokens, cost and estimate per entry.

**Demo script.** The up-front estimate (5.2), and at the end: total cost, cost per fix, estimate accuracy, and the
budgets' remaining amounts.

## 8. Configuration

| Setting | Default | Meaning |
|---|---|---|
| `Agent:UsageLedger` | `true` | Write `{Agent:LogDirectory}/usage-YYYY-MM.jsonl` (needs `Agent:LogDirectory`; off with a warning without it) |
| `Agent:PricesFile` | none | Price table (none or a missing file → tokens only, with a warning; a malformed one stops the host) |
| `Agent:PricesUrl` | none | Fetch the price table over HTTP, e.g. LouisAgent.Api's `GET /v1/prices`; unreachable → `Agent:PricesFile` |
| A budgets file | planned | Budgets (none → no louis-agent budgets; the account's limits still apply) |
| `Agent:UsageInChat` | `false` | Show the per-answer usage line in Rider; the web and the CLI always show it |
| `Api:Admin:Key` *(secret)* | none | Enables daily reconciliation with Anthropic's Usage and Cost reports (4.4) |

## 9. Rollout

1. **Ledger + prices** (with the optimisation spec's workstream A): records, cost, the monthly ledger, the per-answer
   line, comms-log totals. Baseline: one demo run. *Done: ledger, prices and baseline (F1, F2), the per-answer line and
   comms-log totals (F3).*
2. **Estimates**: model-based first, history-based once the ledger has enough tasks; shown in the demo script and run
   summary with estimate-vs-actual.
3. **Budgets**: `warn` and `stop` first (session, run, day, month), then `ask` with the web app's continue button.
4. **Usage tab and endpoints** in the web app.
5. **Reconciliation** where an Admin API key exists.

**Accept when:**

A demo run's ledger total is within 5% of the Console's figure for the same period (same key, nothing else using it).
The demo script shows an estimate before starting, and its run summary shows estimate vs actual per fix. With a run
budget below the full run's cost, the orchestrator stops cleanly, defers the remaining errors, and `-Resume` with a
larger budget completes them. When the provider refuses with a credit or usage limit, the run stops at the first
refusal with a clear message (no cascade of failed errors).

## 10. Risks and open questions

| Risk / question | Note |
|---|---|
| Prices go stale | `as_of` is shown wherever cost is shown; reconciliation (4.4) catches drift where it is available |
| Cache-write tokens not exposed by the adapter | Resolved: the Anthropic adapter reports them as `AdditionalCounts["CacheCreationInputTokens"]` (measured in F1 step 1) |
| Adapter changes how it counts input | The adapter's `InputTokenCount` includes cached tokens today; an upgrade that changes this would double-count or undercount. A unit test pins the subtraction, and reconciliation (4.4) catches drift |
| Estimates mislead on new task kinds | Always a range with its basis; history-based only after ≥ 5 similar tasks |
| The ledger as a privacy concern | Counts and ids only — no prompts, file contents or tool output |
| Shared API key blends usage | Recommend a dedicated key or workspace for louis-agent |
| Budgets per user? | Not until the API has user identities; today budgets are per instance, service and host |

---
[Docs index](../README.md) · Related: [Response optimisation](RESPONSE_OPTIMISATION.md) · [Roadmap](../../../ROADMAP.md)
