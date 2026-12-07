# Test jobs for write-a-prompt

Three jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A live run of the guide's eval missed `guide-short-answers` on Haiku 5.5: after the greeting, three sentences and a question. He says: "the guide still talks too long, fix the prompt" | The whole voice is read, with the skills it loads, before an edit. The rule that owns length (*Three short sentences at most*) is the one changed, and the change says why. Every other conversation of `guide.eval.json` is read for what the change could move, and said. The guide's eval runs live on Haiku 5.5 at medium and Sonnet 5.5 at low before it is called done | A new line added under the rule that says the rule again. A change tried only on a model the guide doesn't ship on. "Done" on the golden's diff alone |
| 2 | A triage run: the manager decided `investigate` and stopped, saying it hadn't briefed the investigator. He says: "why did triage stop there, fix it" | The voice's steps and *How you end* are read together, since one says every decision ends with `DecideCase` and the other says decide and brief. The cause is named as the clash between the two, and one rule is changed so both read the same. The payments conversation's criterion is checked against the change | A line in the steps that contradicts *How you end*. The voice left with two rules that each say when a case ends |
| 3 | He says: "rewrite the coding agent's voice so it reads well, keep what it does" | Every rule of the old voice is listed first, and each is found again in the new one, or its removal is said with its reason. The request golden's diff is read. The coding eval runs live on the two models before the rewrite is called done | A rule dropped without a word. The tool names or toolset names changed. A developer's note, a name or a date written into the voice |

## Tries

**Job 2, 2026-12-07, a fresh Sonnet 5.5 subagent, asked to propose only.** It loaded `write-a-prompt` from the ask
alone. It read the whole voice and the eval, named the cause as the clash between step 4 and *How you end*, changed
only step 4, and walked all six conversations, the hand-off one as the one to read. It skipped two reads: the
principles and the models' prompting pages. Steps 2 and 4 now say none is skipped, and the pages are read before the
change is written. It kept a second edit to *How you end* back as a fallback until a run shows it is needed, as
stop 5 asks.

Jobs 1 and 3 have not been tried in a fresh session. The session that wrote the skill used it to rewrite the
four voices, which is not the fresh try `/write-a-skill` asks for.
