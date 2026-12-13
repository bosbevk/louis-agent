# 1 · Models and providers: a model is chosen as a pair

> **Skill:** #1 in the [goal](../GOAL.md)'s map, with #2 reasoning, #9 sessions, #11 protocols, #14 reliability and
> #15 safety close behind · **Stage:** F199, every session chooses its model and effort (2026-12-13)

Until this feature, a site ran on one model, and the only way to try another was to change a line in the shell's
environment and rebuild the container. A session could name an LLM profile, an eval run could not, and both sites
listed only Haiku's. That made the question we most wanted to ask, "is the dearer model worth it here?", slow to
ask. This write-up says what we built so that the question is one request, what we measured, and what the build got
wrong along the way.

![Models and providers: a model is a pair, resolved by the host before any engine is built, named by a chat, an eval run or an agent's ask, and gated so only the operator leaves the default](diagrams/01-models-and-providers.svg)

## What it is now

A model is chosen as a pair: a model word and an effort word, such as `sonnet at low`. The model word is the
profile's alias, the host's own name for a model, and the effort is how hard it thinks. Each profile under
`Llm:Profiles` carries both, and the host refuses to start if an alias is missing or two profiles share a pair.
Effort became its own choice, so a misspelt word stops the host naming the key, where before a bad value was
quietly dropped.

A chat, an eval run and an agent's ask each name a pair. The host that runs the session turns the pair into exactly
one profile before any engine is built, so an engine is never made and then changed. A pair the host doesn't have is
refused with the list of the ones it does. An agent's own voice file may name the pair it runs on, and an ask may
override it; with neither, an ask of this host's agent is refused rather than guessed.

Choosing a dearer model is a right, so one gate holds it, when a chat is created: only the operator, with the key and
no visitor's tag, may leave the default. A visitor or a signed-in person is refused with a message that names the
default pair they may use, never quietly put back on it. The same rule holds along a visitor's chain of asked agents.

The wire is one shape everywhere: `model` and `effort` replace the old `llm` when a session opens, in its replies and
in the start of an eval run, and nothing is kept for the old one. A stored chat keeps the pair it asked for, so after
a restart it resolves that pair again; if the host no longer has it, the chat answers 404, the web chat's existing
"gone" path, instead of crashing. Each run says what it ran on: the stream's `message_start` carries the pair, a run
records it as `RanOn`, and a new `asked-on` fact checks the pair an asked agent really ran on, whichever source
gave it.

## What we measured

Three evals were recorded live again on 2026-12-13, because the change to `AskAgent` makes their old recordings
stale. The guide's passed 19 of 19 for about $0.49 (run `20261213-054330-guide`); an earlier run, `050942`, at about
$0.50 was redone after the replay finding below. Coding passed for about $0.15 (`20261213-055308-coding`), and triage
for about $0.14 (`20261213-060333-triage`). Both sites now offer `sonnet at low` beside Haiku, and the shell's model
settings are gone. One test turn on Sonnet at low on the site's review copy cost $0.030143 (R0.53), opened only as a
keyed operator's run, which is the gate doing its job.

## Trade-offs

A chat keeps the pair it asked for, so changing the default profile's alias or effort strands every chat stored on
the old pair. They answer 404, and chats expire after 30 days anyway. We took that over keeping a second name for
old data, which the project does not do until something is sold.

Sonnet 5.5 refuses thinking switched off, so the sites' Sonnet profile is `low`, never `off`, and effort is a real
part of the pair rather than a detail of the profile.

## What didn't work

The investigator made two claims that didn't hold once we built. First, the showroom's voices needed a pair: a missing
pair is refused before the visitor rule, so the three of them now name the site's default. Second, "a replay
reproduces it". A replay answers `AskAgent` from its recording and never opens the asked agent, so `RanOn` was empty
and the guide's two `asked-on` facts failed in the replay though the live run met them. The recorder now keeps the
start of each child a call opened beside the call's recorded answer and plays it back, so a replay checks the pair
from the recorded live run. That is also why the guide was recorded a second time.

---
[Docs index](../README.md) · Related: [Learning write-ups](README.md) ·
[Models](../MODELS.md) · [ADR 0117](../adr/0117-one-address-for-every-agent-call.md) ·
[ADR 0063](../adr/0063-a-prompt-says-what-it-is.md)
