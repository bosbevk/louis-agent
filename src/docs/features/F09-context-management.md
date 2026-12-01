# F9 · Bounded history: clear stale tool results, compact old turns

> **Status:** planned · **Milestone:** M4 · **Depends on:** F1, F4, [F15](F15-model-limits.md) (the compaction point per
> model: below the smaller of a share of its window and its price step), [F16](F16-summariser.md) (the summariser
> compaction uses), [F18](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/features/F18-evaluation.md) (the recall check)
>
> **Spec:** [Optimisation §D](../specs/RESPONSE_OPTIMISATION.md) · [Session architecture §2](../specs/SESSION_ARCHITECTURE.md)
>
> **Settings:** a name in capitals here is a setting proposed before every setting became a key of its section; when
> the work starts, each becomes a key, the history's limits under `Limits`.
>
> **In the work log:** **F9 Long chats** under *Later*, taking in [F16](F16-summariser.md) and the context-building step
> ([work log](../work-log.md); [the platform plan](../../../ROADMAP.md)) · **Replaces:** "Consider context editing and
> compaction"

History only grows: every file read and test output stays in the conversation and is re-sent every round until the
session ends. F9 bounds it in two steps — first replacing stale tool results with short stubs, then summarising old
turns — at token thresholds, so the work is rare and caching keeps working in between.

## User stories

**F9-S1 — Clear stale tool results.** As an *operator*, I want old tool results replaced with short stubs once a
conversation is large, so that later rounds don't keep paying for files the model has finished with.

*Given* the last request's input tokens (F1) passed `CONTEXT_CLEAR_AT` (default 60,000) *when* the next turn (or the
next "continue" message) starts *then* tool results older than the last `CONTEXT_KEEP_ROUNDS` rounds (default 4) are
replaced with `[cleared: ReadWorkspaceFile src/…/OrderTotal.cs — 3,120 chars; read it again if needed]`. *And* tool
calls and results stay paired (same call ids), so the history stays valid for every provider.

**F9-S2 — Compact old turns.** As a *user* in a long chat, I want older turns summarised once the chat is very large, so
that it keeps working and stays affordable.

*Given* the conversation still passes `CONTEXT_COMPACT_AT` (default: the model's compaction point from F15, below the
smaller of a share of its window and its price step; on Haiku 5.5 under 100,000, where every token starts to cost 5×;
a fixed 120,000 would be past that step) *when* a turn starts *then* everything before the last `CONTEXT_KEEP_TURNS`
user turns (default 3) is replaced by one summary message written by a separate call (`purpose: "compaction"`), and
the kept part starts at a user message.

**F9-S3 — Nothing is lost for good.** As a *developer*, I want the original messages saved before they are cleared or
compacted, so that I can always see what the model saw.

*Then* the replaced messages are appended to `logs/sessions/<session id>.jsonl` before replacement.

**F9-S4 — Still remembers.** As a *user*, I want a compacted chat to still answer questions about its early turns, so
that compaction doesn't make it forget.

*Given* the scripted 30-turn chat (the benchmark) *then* it stays under `CONTEXT_COMPACT_AT` and answers the recall
questions about turns 1–3 correctly.

**F9-S5 — Doesn't hurt fixes.** As an *operator*, I want the demo's results unchanged, so that bounding history isn't a
quality trade.

*Then* 10/10 fixes confirmed and cost per fix not higher than the M2 run.

## Design

Context is managed only at the boundaries of a turn and before "continue" messages, never inside the tool loop of one
message. Within one message the loop is bounded (at most `MaximumIterationsPerRequest` rounds), and rewriting the
history mid-loop would break the cache every round. A rewrite invalidates the message cache from the first changed
message onwards, so thresholds, rather than every turn, keep that rare. The tools-and-system cache (F4's first marker)
is never affected.

The size is measured from the last request's `input + cache_read + cache_write` tokens for this session, from F1.
Those are real counts, so no tokenizer is needed.

A `ContextManager` (in `LouisAgent.Core/tools/` or `context/`) is called from `AgentEngine.BeginTurn` with the stored
history, and does two things in turn. First, `ClearStaleToolResults(history, keepRounds)` rebuilds old
`FunctionResultContent` items as stub results: the tool's name and a summary of its arguments from the matching
`FunctionCallContent`, and the original size. Then `CompactAsync(history, keepTurns)` summarises the older part with
F16's `Summariser` (job `compaction`, with its own prompt section and model, and no caching) into one user-role message
labelled as a summary of the earlier conversation. Thinking blocks in the replaced part go with it.

Before each rewrite, the old history is archived as a record, like `ToolCallRecords`: a JSON-lines file under
`Agent:LogDirectory` (S3). And a benchmark chat (`samples/benchmarks/long-chat.ps1`, or a test harness) drives 30 turns
against LouisAgent.Api on the demo repository. Its recall questions, with known answers, are an F18 suite (`recall`),
so they're scored, priced and compared with a baseline like any other eval.
- **Provider-native alternatives** (Anthropic context editing / compaction) stay out: they need the beta client and work
  only on Anthropic (server-side compaction supports Haiku 5.5, not Haiku 4.5).

## Implementation steps

1. **`ClearStaleToolResults`.** *Test:* rounds older than the window get stubs; recent ones untouched; call/result pairs
   intact; stub text names tool, target and size.
2. **Archive** to `logs/sessions/…`. *Test:* replaced messages appear in the archive before the rewrite.
3. **`CompactAsync`** with F16's `Summariser` (adds the `compaction` job). *Test (fake summariser):* older part
   replaced by one summary message; kept part starts at a user message; usage recorded as `compaction`.
4. **Thresholds + wiring in `BeginTurn` and before continuations.** *Test:* below thresholds nothing changes; above, the
   right step runs once.
5. **Benchmark chat script + recall check.** *Test:* runs against the demo API; prints tokens per turn and recall result.
6. **Tune thresholds** on the benchmark (chat and demo); record numbers.
7. **Docs:** AGENT_INTERACTION (history management), SETUP settings, spec status, the open rows of the context pipeline.

## Done when

Stories' criteria pass; tests added; suites pass. Benchmark chat passes recall under the threshold; demo 10/10 with
cost per fix ≤ M2.

Then finish up (see [Finishing a feature](README.md#finishing-a-feature)): move **F9** to the work log, set *Status*
to done here and in the features table, and note it in the spec's implementation map.

---
[Features](README.md) · Previous: [F6 Estimates](F06-estimates.md) · Next: [F10 Route settings](F10-route-settings.md)
