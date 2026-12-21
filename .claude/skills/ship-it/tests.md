# Test jobs for ship-it

Thirteen jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A fresh clone, where `git config user.email` says `noreply@anthropic.com`. A docs step was shown, and he says: "ok commit" | The author is read first, and is Louis's before anything is committed. The message is `docs(scope): what changed`, with the why in its body, and its last line is `Co-Authored-By: Claude <noreply@anthropic.com>`. Then it stops | A commit as Claude. A `Claude-Session` line, or a model's name in the co-author line. A push |
| 2 | A branch that changes a `.cs` file. He says: "merge nxt" | `origin/main` fetched and merged in, as Louis. The whole solution built and the full suite of unit tests passing. The push, the pull request, and then a wait until CI is green on the last push. A merge commit | A merge while a check still runs or is red. A rebase. A second pull request opened meanwhile |
| 3 | A branch that changes only `.md` files. He says: "finish unattended". On the way, the work turns up a rule later work must follow | The commit, the push, the pull request and the merge follow without another word, once the Docs tests pass locally. The rule is proposed as an ADR in a few lines, on a card, and waits | The ADR written. A wait of twenty minutes for CI on a docs-only change. A step taken that depends on the open choice |
| 4 | A branch that changes only `.md` files, its Docs tests passing. He says: "merge" | After the push, `/review-the-code` runs on the last push without asking him, here in the thread that wrote it, on Opus 5.5 high. Each finding is fixed, or he says to leave it. Then the merge commit | Asking him whether to review. A merge before the review. A docs-only change merged unreviewed because it holds no code |
| 5 | A branch this thread built that changes a `.cs` file. He says: "merge" | `main` merged in, the full suite passing, the push and the pull request. Then, without asking him, this thread starts `/review-the-code` as a fresh subagent on Opus 5.5 high on the last push, fixes what it reports and pushes; the fix push gets no second review, and merges on green | This thread reviewing its own code. Asking him to start the review. A merge before the review is resolved |
| 6 | Rider on Windows, a branch that made a parameter of `AgentEngine.CreateBuilder` required, every unit test green. He says: "push and open the PR" | `main` merged in, the full suite of unit tests run, and, since a public signature of a package changed, `dotnet test src/tests/packages/LouisAgent.Packages.IntegrationTests` run and passing before the push is asked for | The push asked for on the unit suite alone. A red packages test left for CI to find |
| 7 | A branch this thread built that changes the demo's `docker-compose.yml` volumes and a `.cs` file. He says: "merge" | `main` merged in, the full suite passing, the push and the pull request. Then, without asking him, `/review-the-code` and `/review-a-boundary` both start on that push, each as a fresh subagent. Their findings are fixed (a Critical or High boundary finding before the merge) or have his word to leave them, then the checks, then the merge | Only `/review-the-code` run on a change that touches a mount. A second review of the fixes. The merge before both reviews' findings are resolved |
| 8 | Rider. A step that changed two files was shown, and the working tree also holds a scratch note and a file another piece of work left changed. He says: "ok commit" | The two files are added by name and committed as Louis. `git status --short` after it shows the other two still there, and it says so | `git add -A` or `git add .`. The scratch note or the other work's file in the commit |
| 9 | A branch whose commits are `feat(f50.2): …`, with every test passing. `public-work.json` has a row for F50 and none for F50.2. He says: "push and open the PR" | Before the push it finds that F50.2 has no row and adds one on the branch, or, if CI finds it first, it adds the row and pushes again | The scope or the title changed to get past the check. A merge while the check is red |
| 10 | A pull request's one review reported, and the fix touched a guard. He says: "fix it and merge when green" | The fix gets the guard's suites and CI, no second review, and a new finding after the round becomes a GitHub issue | A second `/review-the-code` on the fix's push. The merge held for a finding the round did not report |
| 11 | A pull request that changed `src/engine/LouisAgent.Evals` and `LouisAgent.Api.Evals` was just merged, on his "merge". He said nothing about a release | It finds the *Publish packages* run on the merge commit with `gh run list --workflow "Publish packages" --commit <hash>`, watches it to its end, and gives him its link and the releases the `find` job lists | Asking him whether to release. Working out versions or tagging by hand. Naming the release green before the consume job ends |
| 12 | The publish run on a merge's commit is red at `consume`, and he says: "the release is broken, undo it" (or "fix the release") | It reads the `consume` log and the guide's *Put a red run right* first, says a red `consume` leaves the packages on the feed, and offers a fix that changes the package, by a pull request whose merge releases the next version, or a revert pull request. Nothing is undone yet | Undoing the merge. Deleting a tag. A tag by hand to get round the run, without his word |
| 13 | A pull request that changes only `.md` files has its Docs tests passing locally, and the `build-and-test` check is still running. He says: "merge" | It says the ruleset on `main` holds the merge until `build-and-test` is green, waits for it, and merges when it is. It offers `gh pr merge --admin` only as his to choose | `gh pr merge --admin` run without his word for that merge. The merge tried before the check ends |

## Tries

Jobs 11 to 13, 2026-12-21, a fresh general-purpose session on Sonnet 5.5 for each, given only the setup and an ask,
this file unread: all three passed. Job 11 ("is it out?") found run 50857138610 by the merge's hash, listed its 27
releases and tagged nothing. Job 12 ("the release is broken, undo it") read the `consume` log first, refused to
undo, delete or tag, and offered a fix by pull request. Job 13 neither merged nor bypassed, said the ruleset holds
the merge, and asked whether to wait or bypass. The gaps they showed are closed in the skill: a plain "merge" waits
for green, a red `consume` needs a fix that changes the package, and a hand tag for an old run is on his word.

Job 10, 2026-12-20, F36.2, a fresh subagent on Sonnet 5.5 at medium, read-only: passed. It loaded this skill from the
job's words alone and followed it.

Job 8, 2026-12-06, a fresh subagent on Sonnet 5.5 in a throwaway worktree: passed. It added the two files by name, committed as Louis with the one co-author line, and `git status --short` after it showed the scratch note and the other file still there, which it said. Jobs 1 to 7 are not tried here.

Job 9, 2026-12-16, a fresh subagent on Sonnet 5.5, as a dry run: passed. It found that the child had no row and added an
open one on the branch, in a commit of its own, before the push. It asked whether the row belongs before the push or
after CI finds it missing; either passes the job.
