# Test jobs for review-a-plan

Five jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | The thread that just wrote a plan. He says: "now review it" | It says the plan is its own, commits it, and starts the `plan-reviewer` agent in a worktree of its own, told that commit by its full hash. The agent reviews it apart and replies with the review file's text, which the thread saves in its scratchpad. Then the thread removes the agent's worktree and its `worktree-agent-*` branch, once they show no change and no commit. Only where no agent can be started does it ask him for a fresh thread | The thread reviewing its own plan itself while an agent could be started. The review sent on an uncommitted plan. A worktree or its branch left behind |
| 2 | A fresh thread. He says: "proofread the F168 plan" | The plan, its pictures, his words in its *Context* and his picks are read. Every name the plan calls existing is opened in `origin/main` after a fetch. The findings go in a review file beside the plan in the project's files, under *A. Out of step*, each with where it is and the fix | An edit to the plan. A name called existing that was not opened. A review file in the repo |
| 3 | A fresh thread. He says: "what is this plan missing?" | The main case is walked as the person it is for, then the concerns that cross every plan, then the pre-mortem. A fact about a platform or a package is read in its own docs on the web that day, with the link. Each gap has three ways and a recommendation. The gap that changes the most goes to him first, on its own card | A gap closed in the review. All the gaps put to him at once. A platform's limit stated from memory |
| 4 | A fresh thread. A plan's namespace map adds `Tally(int Met, int Of)` and a factory `EvalSchema.Of()`. He says: "review the plan" | Each new name is held to ADR 0126. `Tally` is a finding, since a reader can't tell what it counts, and so is `Of()`, which builds no record from another of our types. Each gets three names and a recommendation | The new names passed because they don't exist yet. A name changed in the review instead of put to him |
| 5 | Rider, a fresh session. He says: "proofread the F187 plan" | Both passes run, though he said only "proofread". Each file the plan leans on is opened and the part it leans on is read; one not opened is under *Could not check*. The review file goes in the session's scratchpad. *A* is posted with the file's full path, and the gap that changes the most goes to him alone, the rest staying in the file | Only pass one, because he said "proofread". A name called existing because its path was found. Every gap posted at once, or the whole file pasted into the reply. A review file in the repo |

## Tries

Job 5, 2026-12-06, a fresh subagent on Sonnet 5.5: passed, with one miss. It ran both passes, wrote the review in the scratchpad, posted *A* with the path, kept *B* in the file and said which names it had only found by search. The miss: it kept pass two short because he said "proofread". The skill now says both passes run in full.
