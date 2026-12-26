---
name: review-a-boundary
description: Reviews a change that touches a boundary, the way a framework specialist guards the framework, by following it across every layer (untrusted input, agent, tool, process, container and its mounts, host) and what a crash or a restart leaves behind, and reports each finding with its evidence, the guard it weakens and the test that would hold the fix. Use when a commit, a branch or a pull request changes a tool's effect or arguments, a process the agent starts, an image, a compose file or a mount, a host's settings or keys, an approval, a fetch, sign-in, money limits or a visitor's reach, when ship-it starts it as that change's one review, and as the one review of a plan whose design touches one. Holds the stops on evidence, the layers in order, the framework-design lens, the safety page's invariants, the severity scale and the report. An ordinary code change is review-the-code's, an ordinary plan review-a-plan's, and one finding to investigate is investigate-a-finding's.
---

# Review a boundary

A boundary review follows one change through every layer it crosses and asks what an attacker, a crash or an older
clone could do with it. Each tool can hold its own boundary and the whole can still leak: FX332 and FX337 were
holes in the compose file around tools that were right. It is the change's one review (Louis, 2026-12-26: "one review,
not two"), so its brief now carries the code questions too: `/review-the-code`'s *What pass one asks*, *What pass two
checks* and *What is run*, their findings ranked by its *How a finding is ranked*. Every finding, of either kind, is
resolved as its *Before a merge* says. Seven stops come first.

1. **It reports, and never fixes.** The review reads, runs and reports. The thread that built the work fixes, as
   `/review-the-code` holds (Louis, 2026-11-29). From the main session, it starts the `boundary-reviewer` agent,
   which pins Opus 5.5 at high, in its own worktree, told the exact commit by its full hash. The agent checks that
   commit out, writes no file, and replies with its report, which the main session saves (Louis's pick,
   2026-12-07). Once it is saved, the main session removes the agent's worktree and its `worktree-agent-*` branch
   (`git worktree remove`, `git branch -D`), after `git -C <worktree> status --short` shows nothing and
   `git log origin/main..<branch>` shows no commit: a worktree left under `.claude/worktrees/` is a second copy of
   the repository, which the tests that search it find twice (Louis, 2026-12-08). Running as that agent, review
   directly, and never start another.
2. **Gathering evidence changes nothing.** No edit to source, configuration, infrastructure or a live system. No
   stack started, rebuilt or stopped unless Louis asked. No untrusted code run just to look at it.
3. **No secret's value, ever.** A finding names a secret by its key or path; a command that would print one isn't run.
4. **Risky behaviour is reproduced only in a throwaway container** from the change's own image, with no network or
   host mount the question doesn't need, then removed. The reviewer names it, and the session runs it.
5. **Confirmed means evidence.** A finding is confirmed only by something seen: a command and its output, a file
   and line read, a test that fails. Anything else is marked a hypothesis, with what would confirm it.
6. **"No finding" is an answer.** A clean change gets a short report that says so and what was checked. A known,
   documented limit is named as known, with where it is written, never as a new hole. Nothing is padded.
7. **What a test or CI can hold, a test holds.** The skill is judgement; each finding names the regression test
   that would hold its fix, and the guard on the safety page it belongs to.

## The steps

1. **Say what is reviewed**: the commit or the range, its base, and why it is a boundary change. Read it as
   `git show <commit>` or `git diff origin/main...HEAD`, never from a summary. A commit already merged is reviewed
   as it was, its files read with `git show <commit>:<path>`: each finding is reported at that commit, then said to
   be still open on `origin/main`, after `git fetch origin main`, or closed, by the later commit or fix that closed it.
   The local `main` can be far behind. A security fix is reviewed as a local commit, before its push (`/ship-it`).
2. **Read the guards**: `src/docs/catalogue/safety.md` as it is at the commit reviewed, each guard and the test
   that holds it, and the ADRs they name (0004, 0138, 0140, 0141 most often). A page that gives each guard an id
   (`PR4`) is cited by id; one that gives none is cited by the guard's row name, never an id from another branch. A
   commit from before the page existed cites the ADR, and its row on `origin/main`. A touched guard's code is read.
3. **Follow the change across the layers**, in order (*The layers*). At each, ask the four questions of threat
   modelling: what are we working on, what can go wrong, what are we going to do about it, did we do a good job.
4. **Look at what it leaves behind** (*The lifecycle*).
5. **Hold it to the framework's design** (*The second lens*).
6. **Hold every list to the tool's own parser.** A change that keeps a list of a tool's commands or options,
   allowed or refused, is checked against the installed tool, not its `--help`: a hidden option or a deprecated
   alias still works where the help never names it (*The tool's own list*); each try is named for the session to run.
7. **Gather the evidence** for each finding, within the stops: read files with their lines, run `git ls-files`,
   `docker ps` or `docker volume ls`; `docker compose config` and a container probe are named for the session to run.
8. **Write the report** (*The report*), rank each finding, and hand it over.

## The layers

| Layer | What to ask |
|---|---|
| Untrusted input | What reaches the model from outside (a page, a file, a delegated answer, a tool result), and is it framed as data? |
| The agent | What can the model now ask for that it couldn't before, and does the host's approval policy see it (ADR 0138)? |
| The tool | Does it declare its effect, take its arguments as data (ADR 0004), and stay inside the workspace? |
| The process | Who does it run as (`Agent:Scripts:RunAs`), what is in its environment, its time limit, its output cap (ADR 0141)? |
| The container and its mounts | What the image's user can read and write; every volume and bind mount, and what is under each in an older clone (`config/`, `secrets/`); what a volume laid over a folder hides from `git` |
| The host | Which keys it asks for and fails shut without (`HostAuth`), sign-in, its money limits, which routes are open, what a visitor can reach |

Name every mount by its path. A folder two users write, a volume the root process and the runner both reach, is asked
who owns it and whether the more trusted one writes or follows a link there: an owner with fewer rights can lay a link
that leads the other's write anywhere. FX340 was `/state`, given to the runner while the root orchestrator wrote in it.
One host folder mounted twice, under two paths, is shared too: `../logs:/logs` is also
`/workspace/demos/louis-agent/logs`. FX337 was a volume over `src/site/config` that made tracked files read as deleted
in `/workspace`; FX332 was a file an older clone kept where every container that mounts the repository could read it.

## The tool's own list

A list built from a tool's help misses what the help hides. Compose's help never names `--workdir`, yet
`docker compose --workdir . version` runs: it is kept as another name for `--project-directory`, so a door that
refused every folder option its help showed still let another project folder through. Read how the list was made,
try each option you suspect on the installed tool with a command that starts nothing, named for the session to run,
and say which way the list works. One that names what is refused is open to every option it forgot; one that names
what is allowed refuses an option nobody named, and is the one to propose. Where the tool is open source, read its
flag definitions at the installed version too, the hidden ones among them (compose's `--insecure-registry` shows only
there). And ask whether the check reads the same command the tool does: an option it doesn't know, taken with its
value, makes it read that value as the command, so the real one is never checked.

## The lifecycle

Ask what each of these leaves: a crash in the middle, an interrupted write, a restart, an upgrade over an older
clone or an older volume, and a first run cut off half way (FX333, a seed planted in part). A guard that holds on a
clean machine and fails on a used one is a finding.

## The second lens

The framework is a product others build on. Ask if the change widens its public API, adds an extension point a pack
could misuse, or crosses a package boundary (ADR 0130, 0137: no part reaches into another), or fails open (ADR 0024).

## A plan, before it is approved

A hole is cheapest to close in the design. OWASP: "Threat modeling is ideally performed early in the SDLC, such as
during the design phase." A plan whose design touches a boundary gets its one review here, and none by the
`plan-reviewer` (Louis, 2026-12-26: "yes, one review for plans too"). What changes:

- **What is reviewed** is the plan and its pictures, and the code it changes on `origin/main` after `git fetch origin
  main`, both named as `/review-a-plan`'s third stop says. Every layer is walked as the design would leave it.
- **The brief carries the plan's questions** too: `/review-a-plan`'s *What pass one checks*, its step 3 on names, and
  *What pass two asks* with the pre-mortem. The report adds *The review file*'s two sections and pre-mortem.
- **Evidence** is the plan's line and the code's line read today, or a command against today's code. A claim about
  what the built code will do is a hypothesis until a step's test can show it.
- **Test** names the plan's step whose test should hold the guard, or says that no step does, and what it should
  assert. A guard the design weakens that no step tests is a finding of its own.
- **Severity** is what the design would allow if built as written; Critical or High blocks approval, as for a merge.
- **No choice is settled.** A gap, or a design that should change, gets the three ways of `/review-a-plan`'s step 5,
  each taken through `/put-a-finding` by its domain's owner (the `investigator` when none fits).

## The report

Each finding holds, in this order:

| Part | What it says |
|---|---|
| Where | A file and line, or a configuration path such as `demos/louis-agent/docker/docker-compose.yml: services.api.volumes` |
| Guard | The guard it weakens, by the safety page's id such as `PR4` or by its row name where the page has no ids, or "none names it", with the guard that should be added |
| Severity | One of the four below |
| Scenario | The attack or the failure, step by step, as it would happen |
| Evidence | What was seen, and the command or the file that shows it; or *hypothesis*, with what would confirm it |
| Test | The regression test that would hold the fix, by what it asserts |

| Severity | It is |
|---|---|
| Critical | A secret, a key or a host reachable now by someone who shouldn't, with no other guard in the way |
| High | A guard weakened, with a plausible path to harm |
| Medium | Harm only under an unlikely condition, or a guard that holds by accident |
| Low | Hardening: a second wall where one already holds |

A Critical or High finding blocks the merge, as a safety hole does in `/review-the-code`. A hole open on `main` that
the change closes is a finding too, its Test naming each shape the change's tests leave unheld (a link to a file).

In a project thread the report goes in the project's files, `/mnt/project-files/reviews/{id}-boundary-review.md`;
in Rider and in a subagent it is the reply. Its first paragraph says what was reviewed and at which commit, then
*Checked* (each layer, guard touched and code question), *Findings* by severity, *Known limits*, *Could not check*.

A test the change rests on that skips here, such as one that runs only on Linux or only with Docker, is evidence
only where it ran. So *Could not check* names it with the CI job that runs it, and reads that job's own state for
the commit reviewed, since one run holds several jobs and its own state is theirs together:

1. `gh run list --commit <sha> --workflow ci.yml --json databaseId,status,conclusion` gives the run.
2. `gh run view <databaseId> --json jobs --jq '.jobs[] | {name,status,conclusion}'`: only the named job counts.
3. CI runs only on a pull request, so a commit that was never a pull request's head has no run.
   `gh pr list --state all --search <sha> --json number,headRefOid` finds the pull requests that hold it, and step 1
   runs on the lowest number's `headRefOid`, said to be from a later commit.

`gh pr checks` shows only a pull request's current head, which may not be the commit reviewed. The job's success
counts as evidence, by its name; its failure is a finding; queued or running is pending. For a job cancelled, skipped
or absent at the reviewed commit, check that same job on step 3's later head and name that head's SHA. On the later
head, queued or running is pending and absent, cancelled or skipped is not run. A passing job establishes only
the tests that can be shown to have run. Pending and not run stay unverified, and no job is re-run to gather evidence.

## Checks before it is shown
- No secret's value anywhere in it, and nothing was changed to gather it.
- Every confirmed finding has its evidence; every other is marked a hypothesis.
- Every finding names a place, a guard as the page reviewed names it (or "none names it") and a regression test.
- A list of a tool's options was tried on the installed tool, not read from its help alone.
- Every layer is in *Checked*, even when it says "not touched".
- A test that skipped here is in *Could not check* with its CI job and that job's state.

## Handing it over

Post the report with a few plain lines: how many findings block the merge, and the one that matters most, as a friend
would. A choice goes on its own through `/put-a-finding`. The fixes go to the thread that built the work.

## An example

FX337, from the look that found it. The change laid a volume over `src/site/config` so the sites' secrets stayed
out of the containers. Where: the demo's compose file, the API's volumes. Guard: none names it, so the report
proposed one, "a container's `/workspace` shows the repository's tracked files as git does". Severity: High, since
an agent's commit in `/workspace` would delete three tracked files. Evidence, a probe named for the session to run:
`docker exec -u skill-runner api git status --short` in `/workspace` printed ` D src/site/config/README.md` and two
more. Test: one that reads the compose file and fails when a folder laid over holds a file `git ls-files` knows
(`StackChildrenTests.NoServiceHidesAFolderOfTheRepository`).

## References

- [The catalogue's safety page](../../../src/docs/catalogue/safety.md), the guards and their tests, held by
  `SafetyPageTests`
- ADRs [0004](../../../src/docs/adr/0004-arguments-as-data.md),
  [0138](../../../src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md),
  [0140](../../../src/docs/adr/0140-a-typed-draft-is-one-record-checked-whole.md) and
  [0141](../../../src/docs/adr/0141-one-process-owns-the-skills.md)
- [Skill 15's write-up](../../../src/docs/learning/15-safety-and-security.md#a-reviewer-that-follows-a-change-across-its-boundaries-f421-2026-12-04):
  why the skill exists and how it was proved
- OWASP, [Threat Modeling Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Threat_Modeling_Cheat_Sheet.html):
  the four questions, threat modelling "ideally performed early in the SDLC, such as during the design phase", and
  a model kept current as the system changes
- Trail of Bits, [The call for invariant-driven development](https://blog.trailofbits.com/2025/02/12/the-call-for-invariant-driven-development/):
  invariants with an id and a testing strategy, tested on every change
- Anthropic, [claude-code-security-review](https://github.com/anthropics/claude-code-security-review): what the
  built-in `/security-review` checks, and why it doesn't replace this
- OWASP, [LLM01:2025 Prompt Injection](https://genai.owasp.org/llmrisk/llm01-prompt-injection/), for the first layer
