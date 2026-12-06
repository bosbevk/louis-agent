# CL92: Skills from Nagwag

![CL92 Skills from Nagwag: twelve of the framework's skills take what Nagwag's copies learned, each in a step of its own, and what is Nagwag's alone stays there](diagrams/CL92-skills-from-nagwag-overview.svg)

> **Plan, approved by Louis on 2026-12-06 ("finish CL92 unattended skip review and make pull request wait for my
> merge send findings for investigation").** It says which of the framework's skills change, what each takes from
> Nagwag's copy, and the test job that holds each change. **Branch:** `refactor/CL92-skills-from-nagwag`, one pull
> request. **Elsewhere:**
> how a skill is changed is in `/write-a-skill`, and Nagwag's copies are in
> [its repository](https://github.com/bosbevk/louis-agent-nagwag/tree/main/.claude/skills).

## Context

**What Louis asked,** on 2026-12-06: "bring back to the framework's skills what Nagwag's copies learned", with
"nothing is changed before I approve the plan". Nagwag took sixteen of our skills on 5 and 6 December, rewrote each
for its own repository, and then tried them: once in a trial of 24 jobs, and then in the real work of its next
child. Each miss went back into Nagwag's copy. Some of those misses were faults our own copy has too, since
Nagwag's text started as ours.

**What was looked up.** Every `SKILL.md` and `tests.md` of the fifteen skills both repositories have was read whole
on both sides, ours at `d4f13bda4` on `origin/main` and Nagwag's at `189e74d` on its `main`, with Nagwag's
`check-a-doc` beside our `write-the-framework`. Each difference was traced to the Nagwag commit that made it, with
`git log -- .claude/skills`, and to its two write-ups, `N0.3-the-build-loop.md` and `N0.4-ship-and-write.md`.
Claude Code's [Skills](https://code.claude.com/docs/en/skills) page was read that day: a skill's text "stays there
across later turns" once it loads, and the page asks for a skill to be tried "in a fresh session". Anthropic's
[Skill authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)
still says to "create evaluations BEFORE writing extensive documentation". In our own code,
`AgentOptions.LogContent` is on line 80 today, where `write-the-framework`'s example says 71.

**Not confirmed.** Whether Louis's words of 2026-12-05 in Nagwag's `review-the-code`, "let's take fable out, oppus
high", were meant for the framework too. Whether Git Bash rewrites the path in `git show origin/main:.claude/…` on
his PC, which Nagwag's `04b4d0b` says it does; Step 8 tries it before any line about it is written.

## Design

Every difference between the two copies was sorted into one of three kinds. A *general* one is a rule, a stop, a
check or a trial fix that any repository on the framework needs, and it comes back. One that is *Nagwag's only*
stays there: the bench, the siren, a relay, the armed state, parts bought in South Africa, the pretend twin, record
numbers, "checked by hand until part 2", and its picks to ask before every review and to keep no index of plans.
And where *ours is already better*, because a test holds the rule here or our copy says more, nothing changes, and
Nagwag's copy is left alone too.

### What comes back, skill by skill

The lines column is the file's length today and what the change may bring it to, against the 200 that
`ClaudeMdSizeTests` holds, blank lines counted.

| Skill | The general difference that comes back | From Nagwag's | Lines |
|---|---|---|---|
| `put-a-finding` | A choice an ADR or the plan already names is said first, with its link. The research reads the design rules and the ADRs the choice touches. A page that refuses is not asked again: another source is tried, and the page is named. A value known only from a search result is written with that source, never as settled | `af9ed93`, and the trial's fixes in `889d7dc` | 84 to about 92 |
| `investigate-a-finding` | A finding that is already built is said first, and the pick is put on what is left. A throwaway program is removed, or the answer names its path. With no card tool, the options end the reply as a numbered list. For a plan not built yet, the paste block says what the plan's step must hold | `889d7dc`, `e4f6586` | 115 to about 121 |
| `plan-a-feature` | A plan names the model and the effort for each kind of work. Work that has a row in the work log keeps its id, and a number a plan names with no row is not free. Where to cut a draft that doesn't group its steps is a finding. *Waiting for you* and *Your answers* join the sections, and *Context* gets *What was looked up* and *Not confirmed* | `3609556`, `889d7dc`, `e4f6586` | 122 to about 134 |
| `review-a-plan` | Every ask runs both passes, "proofread" alone too. A path found is not a file opened. Only *A* and the file's path are posted, and each gap goes to Louis on its own. In Rider the file goes in the session's scratchpad. A gap that rests on a claim in the plan is checked as `/investigate-a-finding` checks one. Pass one asks for the model table | `889d7dc`, `8b2c130` | 138 to about 147 |
| `do-a-step` | A plan, a step or a file it names that isn't in the repository is said, never stood in for. What the step waits on outside the repository, such as a package version, a tag or a token, is checked before any file changes. A move no test holds is said before it is moved | `889d7dc`, `f0ff6ad` | 121 to about 128 |
| `finish-a-step` | New files are found with `git status --short --untracked-files=all`, since `git diff --name-only` leaves them out. A build, a test or a format whose tool is refused or missing is said first, and never got round | `889d7dc` | 152 to about 157 |
| `finish-a-feature` | The work's id is searched for in the docs and in `.claude`, and every sentence that still speaks of it as coming is fixed. The plan goes with `git rm`, and the commit waits if the session refuses it | `889d7dc` | 78 to about 82 |
| `write-a-skill` | Every path, test and `file:line` a skill names, its example's too, is opened that day. Each job is tried in its own fresh session, given only its setup and its words, and a job names its setup. A job that turns out not to be a skill is handed over with the draft text for where it does go. Anthropic's `skill-creator` is used beside it where the session has it | `84b625e`, `889d7dc`, `ea9b903` | 194 to 200 at most |
| `ship-it` | `git add` takes the step's files by name, never `-A` or `.`. *Checks before it is shown* is added. Its opening says six stops and lists seven | `3d6f7c4` | 141 to about 149 |
| `open-a-pull-request` | The body says whether the change touches a boundary, and that its boundary review runs on the same push. The description names "update the PR", which its own job 3 already asks. *Checks before it is shown* is added | `dd36120` | 103 to about 113 |
| `draw-a-diagram` | A picture of the same thing is looked for first, and changed, never drawn twice. The refused icon's message is quoted as the tool says it. *Checks* and *Handing it over* are added | `ecad071` | 118 to about 131 |
| `write-the-framework` | It only reports, as a stop. A claim about a design not built yet is "Not built yet", never "Doc wrong". The count of each verdict is said. Its example's line is corrected from 71 to 80 | `2161595`, `ea9b903` | 133 to about 138 |

`write-a-skill` has six lines of room and its changes need about seven, so its step first joins the last two
bullets under its example, which say the same thing twice, and counts the file before it is shown.

### What stays as it is

Three skills take nothing, and a fourth waits for a pick.

| Skill | Why nothing comes back |
|---|---|
| `fix-a-bug` | Nagwag's additions are the pretend twin, the boundary and parts stops, a write-up per fix, and what to do while no code is built yet. Ours already says where a failure is reproduced, with CI's own case, and a fix writes no lesson here (Louis, 2026-12-03) |
| `review-a-boundary` | Nagwag's copy is ours at `d4f13bda`, with its own layers and its guards from records 0004 to 0014. Ours keeps what Nagwag left out: the tool's own list, a folder two users write, and its tries |
| `write-the-docs` | Nagwag added the bench and the data sheet as sources, and checks by hand. Here `ProjectDocsTests` and the Docs tests hold what Nagwag checks by hand |
| `review-the-code` | It is at 200 lines, and every general lesson is already in it. What differs is who starts a review and on which model, which is the first choice under *Waiting for you* |

**`check-a-doc` gets no framework copy.** `write-the-framework` already does that job here: it reads a doc claim by
claim against the code and its test, its description answers "Louis asks whether a doc is true", and its first test
job is "is the debug and logs guide still true?". A second skill for the same job would make Claude guess between
two, which `/write-a-skill`'s third stop forbids. Nagwag renamed it only because it has none of the framework's
pages. The three things its copy learned come back into `write-the-framework`, in the table above.

### The pictures and the map

The overview is drawn. The other four pictures are left out, since this plan adds no type, changes no container or
host, and changes no call or anything held in memory. For the same reason there is no namespace map and no folder
tree: every file it touches is a `SKILL.md`, a `tests.md`, or one of the records below.

**What is reused.** Each change is made with `/write-a-skill`, which already asks for a test job for what a change
is for. No package is added, and no test is new: `SkillFilesTests` and `ClaudeMdSizeTests` hold the skills as they
do today.

## Steps

One step is one skill, in one commit, with its `tests.md` job written before its text. A docs-only step has no
test first, so the job is what stands in for it. Each step ends with the Docs tests of what it touched, and a
review stop.

| Step | Skill | The job its `tests.md` gains |
|---|---|---|
| 1 | `put-a-finding` | A step needs a JSON parser, and an ADR already names the package. He says "add what it needs". It says the ADR's pick first, with its link, and still waits for his yes. It must not offer three packages as if none were picked |
| 2 | `investigate-a-finding` | He pastes a finding with three options about a guard that `main` already has. It says so first, with the file and line, and puts the pick on what is left. It must not recommend building what is built |
| 3 | `plan-a-feature` | A row `F36` is open in the work log. He says "plan the MCP packs". The plan keeps `F36`, and names the model and the effort for each kind of its work. It must not take the next free `F` number |
| 4 | `review-a-plan` | Rider, a fresh session. He says "proofread the F187 plan". Both passes run. The file goes in the scratchpad, *A* is posted with its path, and the first gap goes to him alone. It must not post every gap, or call a name existing because its path was found |
| 5 | `do-a-step` | A step's plan references a package version that isn't on the feed. He says "nxt". It checks the feed first, stops before any file changes, and says what would unblock it. It must not write the reference and find out at the build |
| 6 | `finish-a-step` | A step added two new C# files and changed none. He says "finish it". Both are found with `git status`, formatted and shown. It must not format an empty list from `git diff --name-only` |
| 7 | `finish-a-feature` | A feature's last step is done, and two guides still say it "is planned". He says "finish the feature". Its id is searched in `src/docs` and `.claude`, and both sentences are fixed in the same commit. It must not leave a doc that speaks of it as coming |
| 8 | `write-a-skill` | He says "fix the example in write-the-framework". Every `file:line` the skill names is opened that day, and the one that moved is corrected. It must not copy a line number from the old text. This skill has no `tests.md` yet, so the step writes its first three jobs |
| 9 | `ship-it` | A step was shown, and the working tree also holds a scratch file. He says "ok commit". Only the step's files are added, by name. It must not run `git add -A` or `git add .` |
| 10 | `open-a-pull-request` | A branch changes a compose file's volumes. He says "open the PR". The body says it touches a mount, and that the boundary review runs on the same push. It must not leave the boundary out |
| 11 | `draw-a-diagram` | A guide already has a picture of how a turn runs. He says "add a picture of the turn". The picture there is found and changed. It must not draw a second one of the same thing |
| 12 | `write-the-framework` | He says "is ADR 0141 true?" of a part whose code is not built. Each such claim is "Not built yet", checked against the ADR. It must not write "Doc wrong" for it, or change a file |
| 13 | The close | The write-up's section, the work log's rows, the plan and its picture deleted |

`open-a-pull-request`'s step changes `.github/pull_request_template.md` in the same commit, since the skill says the
two hold the same sections.

### Which model does which work

| Work | Model and effort | Why |
|---|---|---|
| The comparison and this plan | Fable 5.2, medium | The session Louis set for it |
| Each skill's text and its job | The session's own, as he sets it | Short edits to prose, each shown before its commit |
| The code review | None | Louis, 2026-12-06: "skip review". He reads the pull request himself |

## Verification

Each step runs `dotnet test src/tests/engine/LouisAgent.Core.Tests --filter "FullyQualifiedName~Docs"`, which
holds the 200 lines, the two headings every skill has, and that `CLAUDE.md` names the skills there are. The
pull request merges `main` in and passes the full suite of unit tests first. Nothing here spends money.

How each new job is tried is the second choice under *Waiting for you*, and step 8 writes its answer into
`write-a-skill`.

**Done when.** Each of the twelve skills holds its row of the table above and its new job. No skill is over 200
lines. `fix-a-bug`, `review-a-boundary` and `write-the-docs` are unchanged. No skill names a bench, a siren, a
relay, a pretend twin or a South African shop that it didn't name before. Louis has read the write-up.

## Concepts

All of it is skill 7 of [the goal](../GOAL.md), context engineering: a skill is an instruction that loads only for
its job, so a fault in one is found only when the job comes up. The lesson of this work is that a second repository
is a trial of the first one's instructions. Nagwag's sessions met our skills with none of our habits to cover for a
gap, and the gaps they found were ours. It also touches skill 18, testing and shipping, since a `tests.md` job is
to a skill what a test is to code, written first and for what the change is for.

## Waiting for you

Nothing waits. Three choices the comparison doesn't settle went to `/investigate-a-finding`, as he asked, and each
pick is written under *Approved during the build* when it comes back, before the step that rests on it.

1. **Who starts a code review here, and on which model.** `src/docs/CLAUDE.md`'s hard stop says he is asked first.
   `ship-it` and `review-the-code` say it starts by itself after a push. Nagwag took Fable out.
2. **How a changed skill is tried.** Ours says a fresh session before every merge. Nagwag's, in his words of
   2026-12-06, says the real work that uses it. Step 8 and how every new job here is tried rest on it.
3. **Where the model-and-effort rule lives.** In `plan-a-feature` alone, or also in rule 3 of `src/docs/CLAUDE.md`,
   as Nagwag has it.

## Your answers

- **2026-12-06, how the work is cut:** "finish CL92 unattended skip review and make pull request wait for my
  merge". So it is one plan of thirteen small steps and one pull request, not a parent with children, and no code
  review runs on it.
- **2026-12-06, the open choices:** "send findings for investigation".

## Approved during the build

The three open choices came back from `/investigate-a-finding` on 2026-12-06, and each pick is taken, as Louis
said for unattended work on 2026-12-02: "delegate it to investigate finding then pick the one it chooses".

- **Who starts a code review here: the framework's way stays.** It starts by itself after a pull request's push,
  once, on Opus 5.5 high or Fable 5.2 medium. Only the hard stop's sentence in `src/docs/CLAUDE.md` changes, since
  it still says he is asked, where his words of 2026-12-02 ("no you must do it always after a push auto") reached
  `ship-it` and `review-the-code` and never the guide. That is a step of its own, before the close. Nagwag's
  "asked first" and "Opus only" don't come back: its own plan says Fable is out of "Nagwag's table".
- **How a changed skill is tried: ours stays.** "Never not tried" holds, so each skill's new job is run in a fresh
  subagent before the pull request, and what happened goes under *Tries* in its `tests.md`. From Nagwag comes only
  that each job runs alone, given its setup and its words. "Tried in real work" doesn't come back.
- **Where the model-and-effort rule lives:** in `plan-a-feature`, in `review-a-plan`'s pass one, and in the
  sections line of the plans' README. `src/docs/CLAUDE.md`'s rule 3 is not touched. It is written as part of a
  plan's shape, with no date of Louis's, since his words of 5 December were about Nagwag.

So the steps are fourteen: the guide's sentence is step 13, and the close step 14.

---
[Docs index](../README.md) · [Plans](README.md) · Related: [the work log](../work-log.md)
