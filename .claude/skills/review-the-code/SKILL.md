---
name: review-the-code
description: Reviews code that is written, a commit, a branch or a pull request, against every ADR and standard of the repo, and reports findings that each name their file, line, rule and fix, for its builder to fix. Use when Louis asks to review code, a step, a commit, a branch or a pull request, says "review fix merge", or says merge, and after a push that isn't a small fix and touches no boundary, when ship-it starts it without asking. Runs only on Opus 5.5 at high effort, or Fable 5.2 at medium when Louis names it. Holds the check of the model, what is read first, the two passes, what is run, how a finding is ranked, and the review file handed over. A boundary change is review-a-boundary's, a plan review-a-plan's, and how a site looks is review-a-design's.
---

# Review the code

A code review reads a change as it is written, against the plan it answers to and the rules of this repo, and
says what is wrong, what is missing and what is good. Seven stops come first.

1. **Don't ask whether: it runs**, a small fix aside. Louis, 2026-12-02: "no you must do it always after a push auto".
   `/ship-it` says which fix is small, and starts it on a pull request's push, once only ("only 1 review then merge"),
   a security fix's before the push. A boundary change gets `/review-a-boundary` in its place, never both (Louis,
   2026-12-26: "one review, not two"). Opus 5.5 high, or Fable 5.2 medium if he names it (2026-11-29).
2. **Check the pair, and say it.** Before a file is read, say the model and the effort this session is on, and bring
   them to the pair (*The model and the effort*). On any other pair there is no review, not even a first look. The
   review's first line names the model and the effort it ran on.
3. **The reviewer never fixes.** Louis, 2026-11-29: "the code reviewer must not make the fixes he must just report
   the fixes and the implementer agent must fix it". The review reads, runs and reports, with the fix for each
   finding written out. The thread that built the work makes the fixes, also on "review fix merge".
4. **Every standard, and say which.** Louis, 2026-10-24: "we must always review from our ADR and Standards". Each
   ADR and rule that applies is named in the review, with pass, finding or does not apply. "Looks good" is not a review.
5. **Nothing from memory.** A rule is read in its ADR or its rules file that day, a name of code is opened in the
   code, and a fact about a package or a platform is read in its own docs on the web. What could not be checked is
   said plainly, with what would check it.
6. **A choice is a finding, one at a time.** A finding with more than one good answer goes on its own through
   `/put-a-finding`, which takes the owner's recommended option and cards Louis only where it says. Never settled in a fix.
7. **Code is reviewed by a thread that did not write it** (Louis's pick, 2026-11-29). So when the change holds
   anything but docs and this thread built it, it starts the `code-reviewer` agent in its own worktree, told the
   exact commit by its full hash, its plans, and to change nothing; the agent checks that commit out, writes no
   file, and replies with its report, which this thread saves (his pick, 2026-12-07). Running as that agent,
   review directly, and never start another. A docs-only change is reviewed where it was written, its first
   paragraph saying so; it posts the review, then fixes. `/ship-it` says what counts as docs.

## The steps

1. **Check and say the pair** (stops 1 and 2).
2. **Say what is reviewed**: the commit, the branch or the pull request, its base, and what is left out. Run
   `git fetch origin main`, and read the change as `git diff origin/main...HEAD`, never from a summary of it.
3. **Read what the change answers to**: its plan and task in the private planning repository and GitHub Issues, Louis's picks in the thread,
   and the commit messages.
4. **Read the rules that apply, that day**: `.claude/rules/design-rules.md`, the rules file of each kind of
   file the change touches (`.claude/README.md` has the table), and each ADR those name for this change. List
   the ADRs with `git ls-tree --name-only origin/main src/docs/adr/`.
5. **Pass one, the design.** Read the whole change once for what it does (*What pass one asks*).
6. **Pass two, every line.** Read each changed file whole, not only its changed lines, and hold it to the
   rules (*What pass two checks*). Open every name the change calls, in the code.
7. **Run what proves it** (*What is run*).
8. **Rank the findings**, write the review file, run its checks, and hand it over.

## The model and the effort

A skill's header pins one model and one effort, not "one of two" or a question to a person. So the review keeps
this guard itself, and says what it ran on.

| Where | The model is read from | How the pair is set |
|---|---|---|
| The `code-reviewer` agent a building thread starts | The agent's own definition, `.claude/agents/code-reviewer.md`, which pins `claude-opus-5-5` and `high`, since in a subagent `${CLAUDE_EFFORT}` may arrive unfilled or filled with the starting session's effort, never the reviewer's own, and an agent's own account of its effort is not reliable | Pinned by the agent: the thread passes no model and no effort, so the pin holds, and the reviewer effort guard refuses each of its calls unless the effort is high. The review's first line names both |
| A project thread | The session's own record: the model it is set to, and the one that served the last turn | The thread's own tools switch the model and the effort, on his pick. Both hold from the next call to the model, so check the record again before the first file is read |
| Rider, or a terminal | What Louis reads from `/status` (the model) and `/effort status` (the effort), since Claude Code gives a skill no value for the model and Claude's own word for it is not a check (his pick, 2026-11-30) | Claude cannot switch itself. Give him the two commands and stop: `/model opus` and `/effort high`, or `/model fable` and `/effort medium`. Then ask him to run `/status` and `/effort status` and say what they show. The review's first line says the pair is as he read it |

`${CLAUDE_EFFORT}` is as old as the load: read it again after a switch. In a subagent, such as the `code-reviewer`, it may
be unfilled or hold the starting session's effort, so the agent's pin and the reviewer effort guard are the source; with neither, unknown. `fable` and `opus` move to the newest model of their family, so
check by its name that it is Opus 5.5 or Fable 5.2. If not, or the pair can't be reached, say so and stop.

## What pass one asks

Google's guide puts the design first: "The most important thing to cover in a review is the overall design".

| Ask | A finding looks like |
|---|---|
| Does it do what the plan's step or the fix said, all of it and no more? | A done-when not met. A part no plan names (ADR 0055) |
| Does it sit in the right place? | A product named in core, a pack that references a pack, one site's feature in the framework (ADR 0027, 0074, 0084) |
| Does the repo or a maintained package already hold a part it builds? | A second parser, a hand-made retry (ADR 0030) |
| Is a design choice in it one Louis picked? | A pattern chosen with no pick named in the commit or the `<remarks>` (rule 11, ADR 0050) |
| Would each test fail if the code were broken? | A test that passes with the method's body removed. No test seen failing first (ADR 0014) |
| What happens when the model, the network or an outside service fails or is slow? | A failure with no reason carried, a call that can hang (ADR 0005) |
| Can text from the model or a visitor reach a shell, a path or a query? | An argument built into a command line (ADR 0004) |
| Is the cost of each model call measured? | A request that passes the usage ledger, an unknown written as 0 (ADR 0007) |

## What pass two checks

The rules are in the files step 4 reads, and the review quotes them from there. These are the ones a change
breaks most often, with where each is.

| Kind of file | Look for | Where the rule is |
|---|---|---|
| C# | Message text inline, an anonymous type, a choice held as a string, a repeated name not an enum | ADR 0009, 0119, 0024, 0043 |
| C# | More than 200 lines of code in a file (a test 400), a folder with more than one concern, a namespace that is not its folder | ADR 0010, 0034, 0044 |
| C# | A name that doesn't say what the thing is or does by its kind, or needs looking up | ADR 0126 |
| C# | A class or a method with no summary, or one that doesn't read like a person wrote it; a summary over two sentences, a top comment that tells how the thing works inside, a `<remarks>` that names no design pattern, a fact told twice in a file, build history in a comment | ADR 0050, `rules/csharp-summaries.md` |
| C# | A nested conditional, an endpoint that is a lambda, a sum worked out where it stands | ADR 0051, 0045, 0123 |
| C# | A record where a class belongs or the other way, JSON or MongoDB through an anonymous object, a local date | ADR 0040, 0041, 0048, 0046 |
| Razor and Sass | HTML in a page, code in a `.razor`, a grid or a breakpoint in our Sass, a fixed colour, a `#` address | ADR 0125, 0034, 0085, 0124, 0107 |
| A prompt | A name or a date in a text the model reads, a golden file not regenerated | `rules/prompts.md` |
| A test | A test that only runs on Windows, a file added to a ratchet list to get green | ADR 0014, `rules/tests.md` |
| A doc | A statement the code doesn't hold, build history, a list where a doc should talk | ADR 0013, `rules/docs.md` |
| Git | A commit not authored as Louis, a line that names Claude other than the co-author line, a message not in `/ship-it`'s shape | `src/docs/CLAUDE.md`, `/ship-it` |
| The records | The GitHub issue, a fix's row in the fixes table, the row on the `/now` page, the plan, the project's design doc, the write-up | `/finish-a-step`, `/finish-a-feature` |

## What is run

A review that only reads misses what a test says. Run these on the branch, each result in the review with numbers.

1. The tests of every project the change touched (`rules/tests.md` says how they are picked).
2. All the rule tests, a skill's too, since they hold the rules over the whole repo:
   `dotnet test src/tests/engine/LouisAgent.Core.Tests` with no filter, because a filter misses a rule.
3. A rule test scans only its listed folders: for a new project or root, open the test and check the new place is
   scanned; if not, that is a finding.
4. For a pull request, its checks on GitHub. A red or a running check is said, with its name.
5. A failing test: does it read anything the change touched? Run it on `origin/main` in the reviewer's own worktree
   (`git rev-parse origin/main`, then `git checkout --detach <that hash>`), then check the reviewed commit out again.
   If it reads nothing the change touched, fails on `origin/main` as well, and passes in the pull request's CI, it
   goes under *Could not check*, main's and CI's results named; otherwise it blocks (`ProcessRunnerTests` on Windows'
   `sort`; CI's Linux passes).

A cloud container has no .NET until installed, and cannot build the whole solution: run what builds, and say
what was not run and why. A paid run against a model waits for Louis's word (`src/docs/CLAUDE.md`).

## How a finding is ranked

Each finding names its file and line, the rule it breaks with where that rule is, what is true instead, and the
fix or the choice. It is about the code, never about who wrote it, and it says why, as Google's guide asks.

| Rank | It is | What happens to it |
|---|---|---|
| Blocks the merge | A bug, a broken rule or ADR, a missing test, a red test, a safety hole | Fixed by its builder before the merge |
| A choice | More than one good answer, or a rule that clashes with the plan | Through `/put-a-finding`, the one that changes the most first |
| Nit | Polish no rule asks for | Listed as "Nit", his to take or leave |
| Good | Something done well, said plainly | Kept in the review. People learn from what they did well too |

Google's standard is the measure for the whole: a change is ready when it "definitely improves the overall code
health", even if it is not perfect. A broken rule of this repo is not polish, though, since the rules are this
repo's style guide and "the style guide is the absolute authority".

## The review file

In a project thread it goes in the project's files, `/mnt/project-files/reviews/{id}-review.md`, never in the
repo. In Rider the same sections are given in the reply. It talks, as every doc here does.

Its first line is the model and the effort. Then one paragraph: what was reviewed, at which commit, against which
base, and whether the code is this thread's own. Then *What it does* in a few plain lines, *Checked* with a line
per ADR and rule (pass, finding or does not apply), *What was run* with the numbers, the *Findings* by rank, *Could
not check*, and, as they come, *Picks* with the date, whose each was, and his words where they are his.

## Checks before it is shown

- The first line names the model and the effort, and they are one of the two pairs.
- Every finding has its file and line, and its rule was read today where it is written.
- Every ADR the design rules name for this kind of change is in *Checked*.
- The rule tests ran, or the review says why not.
- The review made no fix, and settled no choice.

## Handing it over

Post the review file with a few lines: how many findings block the merge, how many are choices, and the one that
matters most, explained the way a friend would (`src/docs/CLAUDE.md`, rule 4). Then send the choices through `/put-a-finding`
one at a time. The fixes go to the thread that built the work, with the review file: a message to that thread, or to Louis
in Rider. The reviewer commits none of them.

## Before a merge

Louis, 2026-11-29: "this code review skill must run before each merge, and the findings must be resolved, then
merged", and 2026-12-02, that it runs after every push without asking him. The rule is a hard stop in
`src/docs/CLAUDE.md`, and `/ship-it` holds the merge and the small fix that needs no review. Resolved means this.

- The review is of the push, or a security fix's commit, once. Its fixes aren't reviewed again (stop 1), so who fixes
  them brings along the docs and write-up of any fact a fix changes, such as a run re-recorded or a rule moved.
- A finding that blocks the merge is fixed by its builder and its test passes. A choice has its pick, taken
  under `/put-a-finding`, and the pick is built or opened as a GitHub issue by his word. A nit is fixed, or he said to leave it.
- The review file ends with *Resolved*: a row per finding, with fixed and its commit, or left and his words. A
  finding with no row means no merge.
- Then the merge is `/ship-it`'s: his word, and green checks for code.

## An example

On 2026-11-07 Louis said "review fix merge" for CL58, a component's styles beside it (pull request #217, eleven
commits). The review's *Checked* named the plan's nine steps and its done-when, then ADR 0034 with each new file's
line count, ADR 0050, ADR 0057 for four new regexes, ADR 0085 and the rule tests, each with OK, and ADR 0009 and
0024 as not touched. It found five slips with one right answer, each written down with its fix: the branch was
behind `main`, the ADR's number clashed with a plan's, the ADR pointed at a deleted plan, `rules/razor.md` did not
say where a component's styles go, and one summary was wrapped badly. They were fixed in one commit on the branch,
and two nits were left and named. It merged on the last push's checks, green but for one film test that was red on
`main` by Louis's call, and the file is `CL58-pr-217-review.md` in the project's files. Under stop 3 those fixes are
its builder's: the review writes each one out, and the thread that built the work makes them.

## References

- [The design rules](../../rules/design-rules.md), [.claude/README.md](../../README.md) for the rules file of each
  kind of file, [the ADRs](../../../src/docs/adr/README.md), `/put-a-finding` (a choice goes to its specialist) and `/ship-it`
  (a fix is committed and merged)
- Google, [What to look for in a code review](https://google.github.io/eng-practices/review/reviewer/looking-for.html):
  the design first, then every line, tests that fail when the code is broken, and the good things
- Google, [The standard of code review](https://google.github.io/eng-practices/review/reviewer/standard.html):
  code health over perfect, and the style guide as the authority
- Google, [How to write code review comments](https://google.github.io/eng-practices/review/reviewer/comments.html):
  about the code, with the why, and "Nit" for polish
- Claude Code, [Skills](https://code.claude.com/docs/en/skills): `model` and `effort` each take one value, and
  a skill can read the effort but not the model. [Hooks](https://code.claude.com/docs/en/hooks): "There is no `$CLAUDE_MODEL` environment
  variable". [Model configuration](https://code.claude.com/docs/en/model-config): the names `opus` and `fable`
