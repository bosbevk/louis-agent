---
name: write-a-prompt
description: Writes, changes or rewrites a prompt one of our agents reads, so the change fixes what it should and moves nothing else. Use when an agent's voice, a subagent's, a skill under an identity's agents/ folder or the principles are written or changed, when an eval run misses a criterion and the prompt is to be fixed, or when Louis asks to fix, tighten or rewrite how an agent talks or decides. Holds reading the whole prompt first, finding the rule that owns the behaviour, the impact on the agent's other decisions and its eval, Anthropic's prompting rules for the models we ship on, the goldens and the live runs that prove it. A tool's description is describe-a-tool's, and words a person reads are write-the-docs' or write-the-copy's.
---

# Write a prompt

A prompt is everything one of our agents' models reads before it decides: the principles, the voice, the skills it
loads and the tools' descriptions. A line added for one miss changes how the model weighs every other rule. Louis,
2026-12-07: "relook at the whole prompt when making change and how that could impact decision making", "the voice
file". Six stops come first.

1. **Read the whole prompt before any edit**, as the model gets it, never only the lines around the miss.
2. **Change the rule that owns the behaviour.** A new line that says an old rule again, or patches one model's miss
   beside it, makes two rules the model must weigh, and the next miss adds a third.
3. **Say the impact before the edit.** Which other decisions the change could move, and which of the agent's eval
   conversations, each named.
4. **Prove it on the models the agent ships on**, live and judged, before it is called done. Today that is Haiku 5.5
   at medium and Sonnet 5.5 at low (Louis, 2026-12-07: "only make sure haiku medium and sonnet low passes"). A run on
   another model is no proof, and a golden's diff proves only what the model is sent.
5. **A line that changed nothing comes out.** If the run after it misses the same way, the line goes, and the cause
   is looked for again.
6. **Only what the model needs** ([`prompts.md`](../../rules/prompts.md)): no name, no date, no id, no note of who
   decided. A text that asks the model to write out its reasoning is refused by Haiku and Sonnet 5.5.

## The steps

1. **Name the behaviour from a run.** Quote the transcript and the judge's reason, or the fact that failed. A prompt
   is never changed for a miss no run showed.
2. **Read the whole prompt.** `src/engine/LouisAgent.Core/shared/principles.md`, the identity's `voice.md`, every
   skill under its `agents/{identity}/skills/` that the job loads, and the descriptions of the tools it calls. A
   miss that is a tool picked or called wrong goes on in `/describe-a-tool`. Where a
   golden pins what the model is sent, read it there, since that is the order the model reads. None is skipped:
   a rule in the principles or a tool's description can pull against the voice as hard as a line in it.
3. **Find every line that bears on it**, in all of those files, and write them down. Two lines that pull opposite
   ways are the usual cause: triage's steps said "decide and brief", and *How you end* said every decision ends with
   `DecideCase`.
4. **Read the models' prompting pages on the web that day** for what the miss looks like: Anthropic's
   [prompting best practices](https://platform.claude.com/docs/en/build-with-claude/prompt-engineering/claude-prompting-best-practices),
   and the pages for [Haiku 5.5](https://platform.claude.com/docs/en/build-with-claude/prompt-engineering/prompting-claude-haiku-5-5)
   and [Sonnet 5.5](https://platform.claude.com/docs/en/build-with-claude/prompt-engineering/prompting-claude-sonnet-5-5).
   A fix a page measured on one model is measured there only. This is read before the change is written, even
   for a one-line fix.
5. **Ask whether code should hold it** ([ADR 0080](../../../src/docs/adr/0080-a-tool-when-it-improves-the-prompt.md)).
   A rule a check can count or a tool can carry, such as an answer's place in `Offer`, is a tool's or a guard's.
   Judgement stays in the prompt.
6. **Write the change into the owning rule**, by the craft below.
7. **Walk the impact.** Read the whole voice again with the change in it. Then read every conversation in the
   agent's `*.eval.json` and say, for each, whether the change could move it and which way. A change that could move
   one it shouldn't is narrowed before it is run.
8. **Regenerate the goldens** that pin it, and read their diff
   ([Write and run tests](../../../src/docs/guides/write-tests.md#regenerate-a-golden-file)). An on-demand skill and
   the guide's and triage's voices have no golden of their own.
9. **Run the agent's eval live** on each model it ships on, one repeat, judged apart from the
   agent's own model, as its program's `Evals:JudgeModel` and `Evals:JudgeThinking` set it
   ([Run an eval](../../../src/docs/guides/run-an-eval.md)). Read every miss, not only the one fixed.
10. **Commit it with the miss quoted**, and its row in the fixes table when it is an `FX`. The replay test of that
    eval fails until its recordings are made again from the run that passed.

## The craft

What Anthropic's guide measured, and what our runs showed.

| Rule | Why |
|---|---|
| Say why a rule holds, in the rule | The model generalises from the reason to cases the rule didn't name (Anthropic, *Add context*) |
| Say what to do, not only what not to | A rule that only forbids leaves the model to guess the way out (Anthropic, *Control the format*) |
| Write the prompt the way the answer should read | A prompt in prose gets prose back; one in bullets gets bullets (Anthropic, *Match your prompt style*) |
| An example shows the shape better than a description, and it agrees with its rule to the word | Examples are among the most reliable ways to steer format (Anthropic, *Use examples effectively*); one that differs from its rule teaches the difference |
| One rule, one place | A count said in a voice and again in a skill drifts apart, and the model obeys the louder one. `EachRuleIsSaidOnceTests` fails on ten words in a row said twice in one prompt |
| Words a strict reader can't misread: "two sentences, then one question", not "three at most, question included" | Opus read the second as three sentences and a question, twice |
| No "think less", no "answer at once" | Effort sets thinking; the pages say a prompt asking for less doesn't do it |
| Rules that must hold against a pushing user say so | Haiku 5.5's page: the rules hold "when a user argues… or keeps asking" |
| A sequence says what comes next, and in which turn | Both pages: at low effort the model may skip a search or a check, or stop early. Our runs: Sonnet 5.5 at low stopped after `DecideCase investigate` |

## Rewriting a whole prompt

A rewrite is the same job for every rule at once. List every rule of the old prompt first, one line each, and tick
each off in the new one; a rule dropped is said, with its reason. Keep the tool names, toolset names, addresses and
skill names exactly, since code and the evals read them. The run after a rewrite is read against the run before it,
conversation by conversation, not only for its total.

## Checks

- The whole prompt was read, and the lines that bear on the miss are named.
- The change sits in the rule that owns the behaviour, and no other line says the same.
- The impact on every conversation of the agent's eval is written down.
- The goldens' diff is only the change.
- A live, judged run on each model it ships on passed, or its misses are named.
- No name, date, id or request to write out reasoning is in the prompt.

## Handing it over

Show the miss as the run showed it, the lines that bore on it, the change, its impact, the golden's diff and the run
after it with its cost. A choice the runs don't settle, such as a check in code against a rule in the prompt, goes
to Louis through `/put-a-finding`. Then `/finish-a-step`.

## An example

Triage's manager, on Sonnet 5.5 at low, decided `investigate` and stopped: "I haven't briefed the investigator yet."
The whole voice showed two rules on when a case ends: step 4, "decide `investigate` and brief the investigator",
and *How you end*, "you end every decision with `DecideCase`". Haiku read them in order; Sonnet at low stopped at
the first decision. Step 4 was changed to say the brief comes in the same turn and that the investigator's answer
leads to step 5. The payments conversation, which ends on `person` and never investigates, was read and couldn't
move. The triage eval then ran live on both models.

## References

- Anthropic, [Prompting best practices](https://platform.claude.com/docs/en/build-with-claude/prompt-engineering/claude-prompting-best-practices):
  context, examples, format, testing a technique on its model
- Anthropic, [Prompting Claude Haiku 5.5](https://platform.claude.com/docs/en/build-with-claude/prompt-engineering/prompting-claude-haiku-5-5)
  and [Prompting Claude Sonnet 5.5](https://platform.claude.com/docs/en/build-with-claude/prompt-engineering/prompting-claude-sonnet-5-5):
  effort, early stopping, system prompt adherence, reasoning in the reply
- [ADR 0011](../../../src/docs/adr/0011-prompts-are-content.md), [ADR 0063](../../../src/docs/adr/0063-a-prompt-says-what-it-is.md),
  [ADR 0080](../../../src/docs/adr/0080-a-tool-when-it-improves-the-prompt.md),
  [ADR 0134](../../../src/docs/adr/0134-an-eval-is-one-file-of-conversations.md)
- [The prompts' rules](../../rules/prompts.md), [Run an eval](../../../src/docs/guides/run-an-eval.md),
  [Build an identity](../../../src/docs/guides/build-an-identity.md)
