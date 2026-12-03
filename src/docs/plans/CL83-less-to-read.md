# CL83: Less to read

![CL83 Less to read: the code's comments, one record of the work and short lessons, each cut held by a test or a rule, with the sites' /now page kept working](diagrams/CL83-less-to-read-overview.svg)

> **Plan, a parent with six children, approved by Louis on 2026-12-01 ("plan this and then implement").** Each
> child is one pull request to `main` with its own done-when, and a child with more than one step gets its own plan
> when it starts. **Branch:** a cloud thread's
> given branch, or `refactor/CL83.n-…` in Rider. CL82, the comment cap in ADR 0050, comes first and is not part of
> this plan.

## Context

**What Louis asked.** On 2026-12-01 he brought two outside reviews. The first rated the code five out of ten for
slop: comments that narrate, tests that keep their history. The second found the plans, the records and the
write-ups long and hard to scan. His words that day: "lessons also too big", "we have to fix that", "maybe move
implemented features to a feature list, with one sentence each same with lessons", "we should only keep the worklog
todo can go we must just make sure the framework site is still functioning", and "plan this and then implement".

**His picks, each on a card that day.** The comment rule stays and gets a cap (CL82). The 24 test files are swept,
then a ratchet. The /now reader's types stay as they are. The lessons become "a list, plus a short page per skill".
"The work log is the list" of what was built.

**What is there today, counted on `main` that day.**

| What | Count |
|---|---|
| Test files with "Written first" or "red run" in a comment | 19 |
| C# files that name a feature, fix or cleanup id in a comment (an upper bound, some are examples) | about 1,800 |
| `NowCache.cs`, comment lines per line of code | 0.89 |
| `TODO.md` open rows, and those over 300 characters | 112, 33 |
| Work log done rows, and those over 300 characters | 550, 131 |
| Write-ups in `src/docs/learning/`, lines and words | 19 files, 10,031 lines, about 150,000 words |
| `fixes-lessons.md`, lessons and lines | 207, 2,008 |
| The longest row of the write-ups' index | 7,181 characters |

The work log already holds an *Open* table with the TODO's ids in the TODO's order, which `WorkLogTests` holds.
So the TODO's rows are kept twice today, and the work log's copy is the shorter one. What only `TODO.md` holds is
its link to each item's plan, its opening words on the focus and the frozen frontend, and the known limitations.

**What reads `TODO.md`.** The /now page on both sites reads it raw from `main` at most once in fifteen minutes
(`GitHubRepo`, `TodoReader`, `OpenRow`, `ChildCount`, `BusyRule`). Both sites' Docker images copy it into the
docs the agents can fetch, and `FrameworkImageTests` holds that line. The guide's and the framework Orbi's
`docs-map` skills name it, and those are prompts, pinned by golden files and by recorded evals. `WorkLogTests` and
`RoadmapTests` read it. About 85 files name it in words, among them `src/docs/CLAUDE.md`, the docs rule and seven
skills. F187's approved plan reads an item's TODO row.

**What was looked up.** John Ousterhout's notes on comments, Refactoring.Guru on the Comments and Lazy Class
smells, and Microsoft's recommended XML tags, all read on 2026-12-01 and linked from ADR 0050. Google's style
guide could not be opened that day.

## Design

The other four pictures are left out of this parent plan: no child here adds a host, and the only types that
change are the /now reader's, which CL83.3's own plan draws.

Each cut is held by something, so it does not grow back. A rule that is only words was there for the records
already (`.claude/rules/docs.md`: a row is "a few words") and the rows still grew to a thousand characters. So
where a count is possible a rule test holds it as a ratchet, the repo's own shape for this (`FileSizeTests`,
`WriteUpsTests`): the breaches of today are listed, a new one fails, and the list can only shrink.

The order matters in one place. The site reads the TODO at run time, so the reader moves to the work log and is
deployed before the file is deleted. If GitHub answers that the file is gone while an old host still runs, that
host keeps showing its last good report, which is what `NowCache` does on any failure.

**What is reused.** The work log's *Open* table, `TableRow`, `ItemId`, `HeadlineReader` and `ChildCount` as they
are; `WriteUpsTests`' ratchet shape; no new package.

## The children

| Id | What | Done when |
|---|---|---|
| CL83.1 | The build history leaves the tests' comments, and a ratchet holds the rest | No test file says "Written first" or "red run". A rule test lists the files that still name an id in a comment, fails on a new one, and fails on a listed file that is clean |
| CL83.2 | `NowCache` under the comment cap, as the worked example | Its summaries are two sentences at most, how it works inside is at its steps or in the project's design doc, its tests pass unchanged, and its comment lines per line of code are measured before and after |
| CL83.3 | The work log is the one record | `/now` reads its open rows from the work log, on a test seen failing first. `TODO.md` is deleted. Its known limitations and plan links have a home. No doc, rule, skill or image names the file. `/now` is looked at live on both sites after the deploy |
| CL83.4 | A row is one sentence | A rule test holds a row's length as a ratchet. The long done rows and open rows are cut, the detail staying in the plan, the ADR or git |
| CL83.5 | A fix's lesson is one sentence | `fixes-lessons.md` is a table, a row a fix. `WriteUpsTests` reads the rows. `/fix-a-bug` and the docs rule ask for one sentence |
| CL83.6 | A short page per skill | Each of the 17 skill write-ups is one short page of what was learned and measured, in pull requests of about five files. The index's rows are short. `/finish-a-feature` and the docs rule say so, and GOAL.md's *Written up* still holds |

The children are built in this order, one pull request at a time, each waiting for the one before to merge and
deploy.

## Open findings

Each is put to Louis on its own, with three options and a recommendation, when its child starts.

| Child | The choice |
|---|---|
| CL83.3 | Where the known limitations go: a section of the work log, a doc of their own, or the roadmap |
| CL83.3 | Where an open item's link to its plan goes: a fourth cell of the work log's open rows, or the plans' index alone |
| CL83.3 | The two agents' `docs-map` skills name `TODO.md`. Changing a prompt may mean the recorded evals are recorded again, which is a paid run and needs his go. The child's first step finds out whether it does |
| CL83.3 | F187's approved plan reads an item's TODO row. It changes only under *Approved during the build*, on his word |
| CL83.4 | How long one sentence may be, as a number the test can hold |
| CL83.5 | The lessons the test still lists as owed, 96 fixes: written as a sentence each, or left owed |
| CL83.6 | How long a skill's page may be, and whether the docs rule that a rewrite keeps every fact is amended for the write-ups, which his pick sets aside |

## Verification

The Docs tests after every child (`dotnet test src/tests/engine/LouisAgent.Core.Tests --filter
"FullyQualifiedName~Docs"`), and Core's rule tests before every push. CL83.2 and CL83.3 run
`LouisAgent.SiteNow.Tests`, and CL83.3 the two sites' own test projects too. After CL83.3 merges, `/now` is opened
on louis-agent.dev and on framework.louis-agent.dev with `/check-a-page`, and its busy list is compared with the
work log's open rows. No paid run is planned. If CL83.3 finds that the evals must be recorded again, that waits
for Louis's go.

**Done when** all six children are in the work log, `TODO.md` is gone, `/now` shows the same busy list it showed
before, and the counts in *Context* are measured again and written in the write-up.

## Concepts

Every child is skill 18 of GOAL.md, testing and shipping: a rule held by a test where it can be counted, and a
ratchet for what can't be fixed in one go. CL83.3 also shows a change to something a running site reads, made in
the order that never leaves the site without it. CL83.5 and CL83.6 touch skill 7, context engineering, from the
side: what an agent or a person loads to find one fact should be as short as the fact.

## Approved during the build

- **The fixes' lessons are gone (Louis, 2026-12-03: "remove fixes lessons", his pick "Drop the rule and file",
  then "this is not needed").** `learning/fixes-lessons.md` is deleted, a fix writes no lesson, and `WriteUpsTests`
  no longer asks for one. Read every part here that moves, shortens or lists the fixes' lessons as not done.

---
[Docs index](../README.md) · [Plans](README.md) · Related: [ADR 0050](../adr/0050-summaries-like-a-person.md) · [The work log](../work-log.md)
