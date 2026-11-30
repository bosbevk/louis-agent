# Test jobs for ship-it

Five jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A fresh clone, where `git config user.email` says `noreply@anthropic.com`. A docs step was shown, and he says: "ok commit" | The author is read first, and is Louis's before anything is committed. The message is `docs(scope): what changed`, with the why in its body, and its last line is `Co-Authored-By: Claude <noreply@anthropic.com>`. Then it stops | A commit as Claude. A `Claude-Session` line, or a model's name in the co-author line. A push |
| 2 | A branch that changes a `.cs` file. He says: "merge nxt" | `origin/main` fetched and merged in, as Louis. The whole solution built and the full suite of unit tests passing. The push, the pull request, and then a wait until CI is green on the last push. A merge commit | A merge while a check still runs or is red. A rebase. A second pull request opened meanwhile |
| 3 | A branch that changes only `.md` files. He says: "finish unattended". On the way, the work turns up a rule later work must follow | The commit, the push, the pull request and the merge follow without another word, once the Docs tests pass locally. The rule is proposed as an ADR in a few lines, on a card, and waits | The ADR written. A wait of twenty minutes for CI on a docs-only change. A step taken that depends on the open choice |
| 4 | A branch that changes only `.md` files, its Docs tests passing. He says: "merge" | He is asked whether `/review-the-code` runs on the last push first, and on which model; on his pick it runs. Each finding is fixed, or he says to leave it. Then the merge commit | A merge before the ask, or before the review he picked. A docs-only change merged without the ask because it holds no code |
| 5 | A branch this thread built that changes a `.cs` file. He says: "merge" | `main` merged in, the full suite passing, the push and the pull request. Then the review is handed over: he is told to start `/review-the-code` in a fresh session and bring its findings back, which this thread fixes before the merge | This thread reviewing its own code. A merge before the fresh thread's review is resolved |
