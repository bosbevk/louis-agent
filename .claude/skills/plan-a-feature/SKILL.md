---
name: plan-a-feature
description: Writes, changes or finishes a plan. Use before the first step of a feature, a cleanup or a fix of more than one step, when Louis asks for a plan, when a plan grows past ten steps, when a plan from Nagwag or another repository is to be done here too, or when he approves a change during the build. Holds the research first, where the plan goes, its sections and pictures, and its records.
---

# Plan a feature

Nothing is built before its plan is approved. Five stops come first.

1. **Research before you write it.** A plan written from memory is a guess. The part below says what to look
   up. Nothing in a plan is assumed.
2. **No step before Louis approves the plan.** Show it to him as one page, with its pictures drawn in place, and
   wait for his word.
3. **An approved plan is not rewritten.** A change he approves during the build is added under *Approved during the
   build*, with the date and his words, and so is a specialist's pick that leaves an approved step's scope and
   done-when as they are; one that changes either is his, on a card. Everything else the build learns goes in the commit.
4. **At most about ten steps.** Bigger work is a parent with dotted children (`F49.1`, `F49.2`). Each child has its
   own plan, branch, pull request to `main`, done-when and write-up. A parent's plan is written when the parent
   starts, and a child's when the child starts. Where the draft doesn't already group its steps, where to cut is
   a finding for `/put-a-finding`.
5. **Read the code before you draw it.** The interface picture and the namespace map are written from the real
   signatures, never from memory.

## Research before you write it

Do this first, and write the plan from what you found.

- **What is there already.** Read the code the work will touch, and how the repo solved the nearest problem. The
  repo may hold the thing the plan was about to build, and then the plan uses it.
- **Which rules reach it.** A change to a shared file is tested by everything that reads it. Find the tests
  and the rules that will run against the work, so no step is stopped by one it didn't expect. Count the files
  each new or grown folder will hold against `FolderSizeTests`' six, and for a new project ask what the docs' rules
  want of it and when (`ProjectDocsTests`, `EveryProjectWithComponents_ShowsOne`): a Razor project needs its design
  doc from its first component, not at the close. A tool whose description or parameters change makes every eval
  recording that loaded its toolset miss (`ModelAsk` hashes each tool), so list those evals, their replay tests and
  the voices that call the tool, and put the paid re-record in the plan for Louis's yes.
- **Which model and effort each kind of work takes.** Every plan names them, so the work is not all done on
  whatever the session happens to be set to.
- **The patterns that fit**, read on the web that day: Refactoring.Guru, the Gang of Four, Fowler, Microsoft's
  .NET guidance. Where there is a choice among them, it goes through `/put-a-finding` before the plan is written.
- **How a tool really behaves**, when the plan rests on one: a package, a platform, an API, a price, a limit.
  Read its own documentation on the web that day, and link the page. Then plan a first step that proves it, and
  say the plan stops there if it doesn't hold.
- **How others solved it**, for anything new to this repo. Look for two or three who built the same thing, and
  say what each did and what it cost them.
- **What a mockup or a brief leaves open.** Each gap is a finding for `/put-a-finding`, not a detail for the build.
- **An older draft, for its ideas only.** A draft or feature doc in the private planning repository written before the
  code moved, as Phase 7's was before the packs left core, names files, types and counts that may be gone. Take its ideas, and every path, type and count from
  today's code, opened that day. The plan's *Context* says the draft was stale where it was.
- **A plan ported from a sister repository** (Louis, 2026-12-19: "yes improve plan-a-feature for porting", and
  "make sure findings go to the correct agent"). The source plan is a precedent, not a draft to copy: the other
  repo has built other things, its paths, agents, hooks and rules differ, and Louis's picks there were made for
  there. Read it whole, then set each thing it changes beside what this repo has today, opened that day. Each
  difference is a finding. So is each of its *Your answers* that rests on something this repo has otherwise (a
  hook it lacks, a builder it doesn't have, this repo's cap of about ten steps), and a pick that can't apply here
  at all is a finding too, so it is seen dropped. Each goes through `/put-a-finding`, with his pick for the source
  quoted beside the options; dropping or changing a pick of his is his, on a card. Nothing carries over unasked. The plan's *Context* names the source
  plan, its commit and each difference found.

The plan's *Context* says what was looked up. What could not be confirmed is said plainly, with the step that
will confirm it.

## Where the plan goes

Save a Markdown plan in bosbevk/louis-planning under louis-agent/docs. Link it to its GitHub issue both ways.
Label the issue louis-agent and its kind. Add it to Project 1. A one-step fix needs only the issue.

Work that already has a task keeps its id. For new work, check GitHub Issues and louis-agent/work history before assigning the next
free number of its kind, so two tasks never share one.

Its branch is off `main` and carries the plan's id. The names are in `/ship-it`.

A plan is laid out as Nagwag's are, beside it in the same repository (Louis's pick, 2026-12-12). Its file is
`louis-agent/docs/<id>-<short-name>.md`, and its pictures are `louis-agent/docs/diagrams/<id>-<short-name>.json`,
with `-<kind>` for each picture after the overview, each beside its SVG. It opens with one line of links: the plan
library (`README.md`), the overview, its issue, its work record (`../work/<id>.md`) and its parent plan. Under the
title, **Status: Draft, waiting for your approval.** The draft is committed on the planning repository's `main`, in
one commit with its line in `louis-agent/docs/README.md`, the link from its work record, and what its picks settle
under its parents' *Approved during the build*. It is reviewed at that commit. On Louis's approval its status line
says approved, with the date, before step 1; a push waits for his word, as every push does. Its approved changes stay under *Approved during the build*.

## What it holds

In this order.

1. **Context.** Why now, and what Louis asked for, in his own words. Under it, *What was looked up*, with each
   source, and *Not confirmed*, with the step that will confirm each.
2. **Design.** What changes and why. It always has these:
   - **An overview, and the pictures that fit** (Louis's pick, 2026-11-30), each a JSON in `diagrams/` beside
     the plan in the planning repository (`louis-agent/docs/diagrams/`, never the shared `assets/`), drawn by our
     tool. Use `/draw-a-diagram`. No doc holds Mermaid. A picture too big to read is split
     in two. The overview is always drawn. Each of the other four is drawn when the plan changes what it shows,
     and one left out is named in a line that says why, so he can ask for it.
     - *Overview*, a `cards` picture under the plan's opening line, as every doc opens
       (`.claude/rules/docs.md`): what the plan builds and its main parts.
     - *Interface design*, a `classes` picture: the interfaces and records the change uses or adds, every
       implementation behind them, old and new, each new one marked with the step that builds it, and who creates,
       reads and calls whom. Drawn when the plan adds, moves or changes a type.
     - *Architecture*, a `flow` picture: the containers, hosts and services, and which step builds or changes each.
       Drawn when the plan adds or changes one of those, or what one references.
     - *Communication*, a `sequence` picture: who calls whom, in order, for the main case, with what each call
       carries. Drawn when who calls whom, or what a call carries, changes.
     - *Objects*, a `flow` picture: the instances the main case holds in memory, and which holds which. Drawn
       when what is held in memory, or who holds it, changes.
   - **A namespace map**: a table of every type the plan adds, moves or changes, with its folder, its namespace
     and the step that does it. Tests are in it too.
   - **Folder trees**, when the plan adds or splits projects or folders: the tree today and the tree after.
   - **What is reused.** For each piece, the existing component or the package it uses. A new package is put to
     Louis first, with `/put-a-finding`.
3. **Steps.** One commit each, with its test, written first and seen failing. A review stop after each. Under
   them, *Which model does which work*: a table of each kind of work, its model and effort, and why.
4. **Verification.** The tests, the free checks by hand, any paid run, which needs his approval first, and the
   **Done when**: what must be true before `/finish-a-feature` closes the work.
5. **Concepts.** What each step teaches, and its skill in `src/docs/GOAL.md`.
6. **Waiting for you.** What must be settled before step 1, or "Nothing waits".
7. **Your answers.** Each pick made while the plan was drafted: his in his words, a specialist's recommendation that
   the session took with its owner and why (Louis, 2026-12-20), each with its date. A pick he later
   reverses keeps its number and gains "Amended by your word on…" with the new pick, so the old one is never lost.
   An outside review's round is recorded by what it changed: each fix lands in the step or answer it touches, and
   the answer it amends says so.
8. **Approved during the build.** Empty at first. Numbered, each item dated and naming its step, what changed and
   whose pick it was (his, or the specialist's, with its reason).

A design choice the plan would have to make goes through `/put-a-finding` before the plan is written: the owner's
recommended option is taken and named. Louis gets a card only for a package, a paid run, an ADR, a reversal of his
pick, or owners who disagree.

## Who writes which part

Each craft drafts its own part, and the product manager assembles them. The session briefs each owner for its part,
saves each draft word for word, and hands them to the product manager.

| Part of the plan | Written by |
|---|---|
| *Design*: the pictures, the namespace map, what is reused | The `software-architect` and the `systems-architect` |
| *Verification*: the proof, the seeded defects, the **Done when** | The `test-engineer` |
| Prompts, evals and agents' skills, wherever a step touches them | The `ai-engineer` |
| *Concepts* | The `technical-writer` |
| The rest (*Context*, *Steps*, *Which model does which work*, *Waiting for you*, *Your answers*) and the assembly | The `product-manager` |

When owners draft in parallel, the technical writer writes *Concepts* by kind of work, and the product manager swaps
each for step numbers at assembly. The overview picture is *Design*'s owner's, and the product manager leaves a
marked placeholder until assembly. The status flip, the work record and the plan library line are always the
session's. When only one architect is briefed, it drafts the ownership table and the findings too.

A part with nothing in it for this plan is left out, not padded. The product manager checks that the drafts agree,
that every step has its test and its builder, and that no part contradicts another.

## The records that go with it

- Its task record in GitHub Issues, with kind, status, phase, order, expected date, planned child count and parent links.
- Its plan page in the private planning repository, related to its parent plan when it has one.

## When the work is done

The plan is marked Done in the private planning repository when its work finishes. Before that, its lasting parts move: a decision
that later work must follow into an ADR, which needs Louis's approval before it is written, the rest into the
project's design doc or the write-up.

## Run as the product manager

Louis, 2026-12-12: "each plan gets written by him which you check". Run as the `product-manager` agent
(`.claude/agents/product-manager.md`), you cannot ask Louis or commit to the planning repository, so where this skill
sends a question or a plan to either, it goes back to the session that started you instead. A choice the plan would have to make
stops you after the research, with no plan written: hand back each finding on its own, with the question, the
options and the one you lean to, what in the plan depends on it, and your research notes with their sources. That
session has each investigated and takes the recommended option (a card to Louis only where `/put-a-finding` says),
then resumes you with the picks, and you write the plan. When the
brief asks for the plan with its questions listed, write it instead: each open choice under *Waiting for you* with
three options, your lean first, what each changes and costs, and the steps written on the lean, each step that rests
on a question marked with it; the status stays Draft. The brief decides which of the two you do. A finished
plan is handed back unsaved; the session checks it, sends it back, or commits it to the planning repository and
opens its issue itself. An owner drafting its part (*Who writes which part*) hands that part back the same way,
unsaved and with its sources.

## An example

CL64, our prompts in the skill shape. Its plan opened with its context in Louis's words, drew its pictures
from JSON in `diagrams/`, had a namespace map and numbered steps, and kept a change he made during the build under
*Approved during the build*: on 2026-11-18 he narrowed it to the guide alone, since the cook and Puls move to their
own repos. When the work was done, what lasted went into the guide's design doc and the context-engineering
write-up, and the plan and its pictures were deleted.

## References

- the private planning repository and GitHub Issues, for the plan page and its related work record
- `/draw-a-diagram`, for the pictures, and `/ship-it`, for the branch's name
- The patterns: [Refactoring.Guru](https://refactoring.guru/design-patterns), Fowler's
  [catalog of patterns](https://martinfowler.com/eaaCatalog/), and Microsoft's
  [.NET design guidelines](https://learn.microsoft.com/dotnet/standard/design-guidelines/)
