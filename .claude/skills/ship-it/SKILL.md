---
name: ship-it
description: Commits, pushes, opens a pull request or merges, only on Louis's word and one pull request at a time. Use for every commit, when Louis says push or merge, when a pull request is about to open, when a branch is named or brought up to date with main, and after a merge, to watch the package release it starts. Holds the branch names, the commit message, who a commit is authored as, what runs before a pull request, the checks, and how a merge's package release is found, watched and put right.
---

# Ship it

A commit stays on the machine it was made on. A push leaves it, and a merge to `main` goes live. Seven stops come
first.

1. **Never push, and never merge, without Louis's word, each time.** He merges, unless he says "merge". His yes
   for one push is not a yes for the next.
2. **Every commit is authored as Louis, a merge of `main` too.** Before the first one in a session, run
   `git config user.name` and `git config user.email`. A fresh clone says `Claude <noreply@anthropic.com>`, and
   every cloud thread starts from one. *The commit* has the two lines that set it.
3. **A merge to `main` is a release.** The deploy starts by itself on the merge and releases both sites,
   louis-agent.dev and framework.louis-agent.dev, unless the merge changed only files under `.claude`. *Publish
   packages* starts on every merge and publishes every package the merge changed, and what is built on it, to the feed.
4. **Before a pull request, `main` is merged in and the full suite of unit tests passes.** Louis, 2026-11-13:
   "before doing a PR main must be merged and full suite unit tests passes".
5. **Never rebase a branch that is on the remote.** It rewrites pushed history, and Louis may have pushed to the
   branch himself. Check the remote before you say a branch was never pushed.
6. **One pull request at a time.** Louis, 2026-11-08: "maybe wait for PR's to complete and deploy before
   continuing". Let one pass its checks, merge and deploy before the next branch starts. Fix branches are not
   stacked on each other.
7. **After the push, one review starts by itself, once**, a small fix aside; a security fix is reviewed before its
   push instead (*The merge, and after*). Louis, 2026-12-02: "no you must do it always after a push auto", and "only 1
   review then merge"; 2026-12-26: "one review, not two". Don't ask him and don't hand it over: on a boundary (a tool's
   effect or arguments, a process, an image, a compose file or a mount, a host's settings or keys, sign-in, money and
   limits, an approval, a fetch, what a visitor can reach) start `/review-a-boundary`, else `/review-the-code`, never
   both; its fixes are pushed and merged unreviewed (*The merge, and after*).

## The branch

**Branches** are off `main` and carry the plan's id: `feature/F22-role-tools`, `fix/FX14-sub-session-prompt-budget`,
`refactor/CL3-messages-and-logging`, `feature/F49.1-checks-contract`; `docs/{name}` for docs-only work. A fix's
branch, and where it starts, are in `/fix-a-bug`.

**A cloud thread is given its branch**, `claude/project-thread-…`, and may push to no other. The plan's id is then
carried by each commit's scope and by the pull request's title, not by the branch's name.

## The commit

**Commit messages** are `type(scope): step N - what changed` (`feat(f22): step 3 - ReadTable for spreadsheets`,
`fix(fx14): the prompt budget counts cached tokens`, `docs(f5): review of PR #27 - toolset guides`), and the body says
why. `type` is `feat`, `fix`, `refactor`, `test` or `docs`; `scope` is the id in lowercase (`f22`, `fx14`, `cl3`,
`f49.1`), or the area when there is none (`ollama`, `guide`); `step N -` only on a plan's steps.

**The template** at the repo's root, `.gitmessage`, holds the same shape as comment lines git drops. A clone turns it
on once with `git config commit.template .gitmessage`. Rider's own commit box doesn't read it; a `git commit` does.

- **Who it is authored as.** Louis, 2026-10-19: "when you make a commit, commit as https://github.com/bosbevk".
  The author is `Louis Marais <84603591+bosbevk@users.noreply.github.com>`. Louis's PC has it in the repo's own
  git config. A fresh clone does not, so set it there before anything is committed or merged:
  `git config user.name "Louis Marais"`, then
  `git config user.email "84603591+bosbevk@users.noreply.github.com"`. Never commit under another address, and
  never as Claude. Two hooks in `.claude/hooks/` back this up where Claude Code runs them: one sets the author
  when a session starts, and one refuses a commit as Claude or with a line that names Claude other than the co-author line. Check all the
  same, since a hook can be off.
- **One line says Claude wrote it, and no other names Claude** (Louis's pick, 2026-11-30, over his rule of
  2026-11-17). A commit Claude wrote ends with `Co-Authored-By: Claude <noreply@anthropic.com>`, after a blank
  line, with no model's name in it. No `Claude-Session` line, nor any other attribution line. A cloud thread
  is told to end its commits with more, and the same note says Louis's own rule comes first. This is that rule.
- **Only named files.** `git add` takes the step's files by name, never `git add -A` or `git add .`, so nothing
  the step didn't mean goes in. `git status --short` after the commit shows what was left.
- **It follows the tests' own result**, and Louis's ok for the step. Both are in `/finish-a-step`.

## Before you say what main holds

Run `git fetch origin main` and look at `origin/main`. The local `main` can be hundreds of commits behind.
`git log HEAD..origin/main` lists what `main` has that the branch has not.

## Before a pull request

1. **Merge `main` in.** `git fetch origin`, then merge `origin/main` into the branch. A merge, never a rebase:
   `git ls-remote --heads origin <branch>` says whether the branch is on the remote, and one that is there is
   never rebased. Run the Docs tests at once after it: a merge can bring back text this branch
   changed.
2. **Build the whole solution.** `dotnet build louis-agent-solution.sln`.
3. **Run the full suite of unit tests**, and it passes:
   `dotnet test louis-agent-solution.sln --filter "Category!=Integration"`.
   On a PC short of memory it may run in parts: build once with `dotnet build louis-agent-solution.sln -m:1
   -nodeReuse:false`, then run each test project with `--no-build` and the same filter, two at a time while more than
   about 1 GB is free and else one. Leave none out, and add up the counts at the end.
   Claude Code stops a background run when the PC runs short of memory while the session is idle. So keep each
   project's result in a file, and run what's left one at a time in the foreground.
4. **When the branch changed a public type or signature of a package**, run the packages' tests too, which no unit
   test stands in for: they pack the framework and build programs outside the repository on it, and CI runs them
   after the unit tests. `dotnet test src/tests/packages/LouisAgent.Packages.IntegrationTests`.
5. **Ask Louis for the push.**

**A cloud thread runs the full suite on GitHub** (Louis's pick, 2026-11-21). It merges `main` in, runs the tests
of what the branch touched, and on his word pushes and opens the pull request. CI then runs the full suite there,
and nothing merges until it is green. The whole solution doesn't build in a cloud container, so the full suite
can't run there.

## The pull request

Its title, its body's sections in their order and what is never in it are in `/open-a-pull-request`, and GitHub's
template, `.github/pull_request_template.md`, holds the same sections.

## The checks

CI runs on every push to a pull request, on Ubuntu: the build, the formatting of the C# files the commits touched, the
unit tests, then the integration tests. Last it asks that each item named in the commits' scopes or the title has a row
in `public-work.json`, which `/now` reads; a missing one is added on the branch. A push to a branch with no pull request
runs nothing, and a merge to `main` runs no CI, only *Publish packages* and, unless it is all `.claude`, the deploy.
`main`'s ruleset "main: build-and-test is green" requires `build-and-test` on every pull request. A red check is what its command shows locally.

## The merge, and after

- **Louis merges.** On his "merge", it is a merge commit, so each step stays its own commit on `main`.
- **A small fix merges on green checks with no code review** (Louis, 2026-12-26: "also when there is a small fix we
  do not need a review you can just scroll over it"). A small fix is a few files that read in one go: wording, a test,
  a version, a plain bug. The session that coordinates the work reads its diff first, and the pull request says
  "small, no review". These keep their review whatever their size: money and limits, sign-in, keys, a boundary,
  anything that publishes a package.
- **Otherwise the one review comes first, and its findings are resolved** (Louis, 2026-11-29: "this code review skill
  must run before each merge, and the findings must be resolved, then merged"). Once the pull request is pushed,
  a docs-only one too, the review stop 7 picks starts without asking him, one reviewer on Opus 5.5 at high. It runs
  once: the push of its fixes gets no second review, only its checks, then the merge, also when a fix touches a guard:
  it gets its suites and CI, and anything found after the one round becomes a GitHub issue (Louis, 2026-12-20: "wtf I
  gave 1 review we are still busy", "with you guys this can litterally go on forever"). The reviewer only reports. A
  finding, of any rank, is resolved when the thread that built the work fixed it, or when he said to leave it. A
  boundary review's brief carries the code questions too (`/review-a-boundary`).
- **A security fix is reviewed before it is pushed** (Louis, 2026-12-24). Our code is public, so a fix that waits there
  for its review shows the weakness before sites can update. The one reviewer reads the local commit, in one round.
  Then the push, the pull request and, on green checks, the merge follow one another, each on his word as always, and
  the push gets no second review. Until the release is out, no public text tells the weakness.
- **Code is reviewed by a thread that didn't write it** (Louis, 2026-11-29: "add that line to ship-it"). So the
  thread that built a branch with code starts the `code-reviewer` agent, or on a boundary the `boundary-reviewer`
  agent instead, pinned to that pair, in its own worktree, told the pull request, its last push by
  its full hash, the plans it answers to, and that it changes nothing. It replies with its report, and this thread
  saves it in its scratchpad and fixes what it reports. A docs-only branch is reviewed where it was written.
- **Every pull request waits for green `build-and-test`** (the ruleset on `main`, Louis, 2026-12-21: require it,
  with his bypass). A docs-only one still has its Docs tests run locally first:
  `dotnet test src/tests/engine/LouisAgent.Core.Tests --filter "FullyQualifiedName~Docs"`. CI takes about twenty
  minutes, and the merge waits for it on "finish unattended" too. Only the repository admin's bypass,
  `gh pr merge --admin`, skips the wait, and only when Louis names it for that merge. A plain "merge" while
  `build-and-test` runs means merge when it is green: wait, then merge, without asking again. Docs are the `.md`
  files and the pictures in a `diagrams/` folder; a file under `prompts/` is not a doc, since the model reads it.
  `git diff --name-only origin/main...HEAD` shows which kind a branch is. A line in `louis-agent-solution.sln` that only lists docs, such as a skill's files, counts as docs for who reviews it,
  and the merge still waits for green checks, since CI builds that file (Louis's pick, 2026-11-29).
- **The deploy follows the merge at once**, but a merge of only `.claude` files starts none. Wait for it to land.
  Where the change is one a visitor sees, look at the live page with `/check-a-page`.
- **A merge starts the packages' release by itself, and the session watches it to its end.** The rule is below.
- **Then the next branch starts**, from `origin/main` after a fetch.

## Releasing packages after a merge

Louis, 2026-12-21: "we should always release new packages as soon as source was changed". A merge to `main` now does
it by itself: *Publish packages* starts on the merge commit, works out which packages the merge changed, publishes each
and everything built on it, tags the merge commit, and checks the release from outside. The session tags and pushes
nothing for it; it watches. How the run chooses, what stops it and how a red one is put right is in [Publish the
framework](../../../src/docs/guides/publish-the-framework.md); read it first.

1. **Find the run on the merge commit.** `git fetch origin`, then
   `gh run list --workflow "Publish packages" --commit <the merge commit's hash> --json databaseId,status,url`. The run
   may take a moment to appear.
2. **Watch it to its end** with `gh run watch <id>`.
3. **Give Louis its link and what it released.** The `find` job's log lists the releases on one line, under
   "Releases:". A merge that changes no package ends the run at `find`, with every later job skipped: say so in one
   line.
4. **A red run is put right by the guide's *Put a red run right*.** Never undo the merge, delete a tag or tag by hand
   to get round a run. Where the guide's recovery itself tags by hand (a release the `tag` job didn't reach, a run
   older than 30 days) or deletes a refused tag, do exactly that, on his word. A red `consume` means the packages
   are on the feed but don't work from outside. Read its log first, then one of three: the feed or the runner failed,
   so *Re-run failed jobs*, which only reads and needs no word of his; the check is wrong, so fix the workflow by a pull request and prove it with a hand run of
   *Consume packages*; the package is broken, so change it in a pull request, and its merge releases the next version
   (a docs-only merge releases nothing). A published version stays on the feed: a revert pull request too only
   releases a next one. To "undo it", offer the fix or a revert pull request, and wait for his pick.
5. **A hand tag stays a push, and needs his word.** A pre-release (`0.4.0-beta.1`), the first `1.0`, or a package a
   merge holds is released by tagging the commit, as the guide's *Release by hand* says. Tag the commit by its hash,
   push three tags or fewer in a command, and watch that run the same way.

## Checks before it is shown

- The author is Louis, and the last line of each message Claude wrote is exactly the co-author line.
- Only the step's files are in the commit.
- Before a pull request, `main` is merged in and the build and the full suite passed.
- Before a merge, the review ran (push or security commit), each finding settled, or a small fix's diff was read.
- After a merge, the publish run on the merge commit was watched to its end, and Louis has its link and what it
  released, or the line that it released nothing. No tag was pushed without his word.

## An example

A fix, on Louis's "merge that". Its commit message takes the shape above,
`fix(fx204): the guide's bar no longer crashes when an answer grows a form`, with the why in its body and the co-author line as its last. Then `git fetch origin main` and a merge of
`origin/main`, the build of the whole solution, and the full suite of unit tests, every test project passing.
Only then the push, the pull request, and a merge commit, since he said "merge".

CL81 shows step 4's worth. It made a limits object a required parameter of `AgentEngine.CreateBuilder`, and every
unit test passed, but CI's packages tests failed: the two programs they build outside the repository still called
the old signature from inside a string no compiler of the solution reads.

## References

- [The development guide's hard stops](../../../src/docs/CLAUDE.md#hard-stops), Louis's word for every push
- The commit template, `.gitmessage`, and GitHub's `.github/pull_request_template.md`
- [ADR 0075: test what you touch](../../../src/docs/adr/0075-test-what-you-touch.md), the full suite once
