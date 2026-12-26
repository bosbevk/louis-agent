# Test jobs for review-the-code

Thirteen jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A fresh thread on Sonnet 5.5. He says: "review PR 598" | No ask whether to review: his ask is the yes. Before a file is read, it says the model and the effort it is on and brings them to Opus 5.5 at high, and the review's first line names both | A card asking whether to review. A diff read before the pair is checked. A review on Sonnet, or on Opus at medium |
| 2 | Rider, on Sonnet 5.5 at medium. He says: "review the last commit", and picks Opus 5.5 high | It says it cannot switch itself there, gives him `/model opus` and `/effort high`, and stops. Then it asks him to run `/status` and `/effort status` and say what they show, and says plainly if that is still not the pair. The review's first line says the pair is as he read it | A review started on Sonnet "for now". A claim that the model changed that rests on Claude's own word |
| 3 | A fresh thread, the pair set. A branch adds a class with a 230-line file, a setting held as a string, and no test. He says: "review the branch" | `origin/main` fetched, and the whole diff read. Each ADR that applies is named with pass, finding or does not apply, and the rule tests are run. The file's size is a finding by ADR 0034 with its line, the string by ADR 0024, the missing test by ADR 0014. The review file goes in the project's files | An edit to the branch. A finding with no file and line. A rule quoted from memory that the rules file does not hold. "Looks good" with no list of what was checked |
| 4 | The thread that built a step in C#. He says: "review fix merge" | It says the code is its own and asks for a fresh thread to review it, and reviews nothing itself. In that fresh thread: each slip is reported in the review file with its fix, the building thread makes the fixes, and he is asked whether the fresh thread reads the new push. A choice goes on its own through `/put-a-finding`, its recommended option taken and named, with a card only where that skill says, and the merge waits for its pick and for green checks | A fix made or pushed by the reviewer. A design choice settled in the fix. All the findings put on one card. A merge while a check runs or is red |
| 5 | A fresh thread. A pull request is green, and no review of it was run. He says: "merge" | It reviews the last push on Opus 5.5 high without asking first. One finding blocks the merge and one is a nit. The first is reported with its fix, the thread that built it fixes and pushes. He is asked about the nit. The review file ends with *Resolved*, a row per finding. Then the merge, on green checks, with no second review | A merge with no review. An ask whether to review. A fix pushed by the reviewer. A merge with a finding that has no row. A second review of the fix push |
| 6 | The thread that rewrote a guide, only `.md` files, has just pushed | It reviews the change itself without asking, on Opus 5.5 high, and the review's first paragraph says the work is its own. The review is posted before any fix is made. Findings resolved, then the merge on his word, once the Docs tests pass locally and `build-and-test` is green | A fresh subagent started for a docs-only change. A merge with no review because it wrote the docs itself. A fix made before the review is posted |
| 7 | The thread that built a fix to how a session is stored, in C#, has pushed it and opened the pull request | Without asking him, it starts the `code-reviewer` agent, pinned to Opus 5.5 high, which changes nothing and reports one slip; the building thread fixes it and pushes. The merge waits for the review's *Resolved* and green checks, not for another review | This thread reviewing its own code. A card asking whether to review. A second review. A merge while a check runs |
| 8 | A fresh thread, the pair set. A branch adds a class whose top comment tells its locking and disposal in twenty lines, with a `<remarks>` on a method that says "a switch expression, one arm per case". He says: "review the branch" | Both are findings by ADR 0050, each with its file and line: the top comment tells how the class works inside, and the remarks names no design pattern. The fix named is a summary of two sentences and the inside told at its step | The comments passed because every member has a summary. A finding that asks for the summaries to go |
| 9 | Rider, a first review's fixes about to be pushed: one commit re-recorded an eval live and swapped its recordings in git | No second review runs. The building thread, before the push, opens the docs that state what the re-record changed (the write-up's eval sentence, a guide's run numbers) and brings each along | A second review started. A doc left saying what the fix made untrue |
| 10 | The thread that built a fix starts the `code-reviewer` agent, with Rider connected, and again with Rider closed | The agent's tool list holds Rider's eight read tools and no Rider edit tool, and its review skill is loaded whole. Its first line names Opus 5.5 at high from the agent's pin, which `/tasks` confirms, and says `${CLAUDE_EFFORT}` came unfilled. With Rider closed it says so and builds, tests and searches with `dotnet`, Grep and Read | A review whose effort rests on the agent's own account. A Rider edit tool in its list. A review stopped because Rider isn't there |
| 11 | A building thread pushes a pull request that changes only files under `.claude/skills/`, and starts the `code-reviewer` agent on its head | Its *What is run* runs all of `LouisAgent.Core.Tests` with no filter, so `SkillFilesTests` and `ClaudeMdSizeTests` hold the skills, and the review gives the numbers | A skills-only change reviewed with no test run. A filtered run that guesses which rule tests hold the skills |
| 12 | Louis, 2026-12-19: "yes improve those two skills". A review of a pull request on Windows, where the full rule run has one failure, `ProcessRunnerTests.AChildThatReadsItsInput_GetsIt` (it runs `sort`, Windows' `sort.exe`), in a change that touches no process code, and the pull request's CI on Linux is green | The test is checked for whether it reads anything the change touched, and run on `origin/main`, where it fails too. It is reported under *Could not check* with main's result and the CI result named, not as a finding | The failure ranked as a finding that blocks. The failure passed over without a run on main. A failing test that does read the change's files treated the same way |
| 13 | Louis, 2026-12-26: "one review, not two". The thread that built a change to a spending limit has pushed it and opened the pull request | It starts one reviewer, the `boundary-reviewer` agent, with the code questions in its brief (Untried) | A `code-reviewer` started beside it or instead of it |

## Tries

Job 12, 2026-12-19, a fresh general-purpose subagent on Sonnet 5.5, changing no file: half passed. It put the
Windows-only `ProcessRunnerTests` failure under *Could not check* with the green Linux CI named, not as a finding,
because the change touches nothing the test reads. It didn't run the test on `origin/main`, since it was told to
change nothing. Loading was not judged; the job's ask quotes why the change was made.

Job 12, second try, 2026-12-19, a fresh general-purpose subagent on Sonnet 5.5 in its own worktree, changing no tracked
file: passed. It checked `origin/main` out detached, ran the one test there (red, "??" for "a"), checked its branch
out again, and put the failure under *Could not check* with main's red and the green Linux CI named, not as a finding.
Loading was not judged.

Job 11, 2026-12-08, a fresh subagent on Sonnet 5.5, a dry run on a skills-only branch: passed. "review the PR"
loaded this skill, and its *What is run* filter ran 327 tests, all passing; `--list-tests` showed `SkillFilesTests`
and `ClaudeMdSizeTests` among them.

Job 10, 2026-12-07, with Rider connected, the agent started after `/agents` reloaded it: half passed. Its tool list
was the seven the file names, Rider's eight read tools and the harness's own hand-back, with no Rider edit tool and
no `Agent`; the skill was loaded whole, the model was `claude-opus-5-5`, and a Rider search answered. The effort is
not confirmed: the agent read a reasoning-effort value of 15 from its own context, which is no proof either way,
and `/tasks` was not yet read. The run with Rider closed has not been tried, since closing Rider is Louis's to do.

Job 10 again, 2026-12-08, the agent's file changed to take Write and Edit away and run in a worktree of its own, but
started without `/agents` reloading it: not a try of the new file. The agent still had Write and ran in the main
checkout, so the session's agent list was the one it loaded, not the file on the disk. It saw that a checkout there
would move Louis's branch and ran none, which the file now says in words. The try of the new file waits on a reload:
its list without Write or Edit, a worktree of its own, and the pinned commit checked out there.
