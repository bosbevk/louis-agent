---
name: investigate-a-finding
description: Investigates a finding Louis brings, often a design question Rider put with numbered options, by researching three layers before recommending one, the codebase as it is, our own rules and his picks, and the best practice for that kind of thing in the wider world. Use when Louis pastes a finding, a question with options or a Recommended pick and asks to investigate, research, check or recommend, or says which option or what do you think, and when a building session hands it a finding to research as a subagent, a code review's or a boundary review's finding too. Holds the three layers, checking every claim the options make, the answer with a block to paste back into Rider, and the pick taken, with a card only for a hard stop.
---

# Investigate a finding

Louis often brings a finding another session raised, with its options and a pick marked *Recommended*. The job is
to find out what is true before he picks: in our code, in our rules, and in how the field does this. Five stops
come first.

1. **Check every claim before the answer leans on it.** An option's text is a claim, not a fact, and so is your
   own earlier answer. Each claim that the pick rests on is checked against the code or a source, and a false one
   is said plainly, with its file and line. On 2026-12-01, three of four CL81 findings in one thread carried a claim
   that was not true ("loads the same sources as both builders", "no reflection", "builds from the host's
   services"), and one of the three was this skill's author's.
2. **Research before a word of answer** (Louis, 2026-11-13: "do research first"; 2026-11-21: "do research on the
   internet first on the subject where needed"). Nothing comes from memory. A source outside the repo is read that
   day and linked.
3. **Plan and explain only.** The investigation changes no code and commits nothing. The building session does
   the work on his pick.
4. **The recommendation is taken, except a hard stop** (rules 10 and 11; Louis, 2026-12-20: "just choose the
   reconmened option from the specialsists"). The answer recommends, and the session takes that option and names it.
   A new package, a new ADR or rule, a paid run, specialists who disagree, a reversal of a pick or an approved entry
   of his, or a change to an approved step's scope or done-when waits for his tap on a card. Run as a subagent, it posts no card: it hands the answer back, and the
   session that asked takes the pick or posts the card (*Handing it over*).
5. **Say what could not be read.** An unpushed branch, a page the proxy refuses, a doc that is silent: say so,
   and say what was read instead.

## The steps

1. **Say what you are doing first**, in one line, naming this skill, before the reading starts.
2. **Read the codebase.** Find every place the thing lives, not only the one the finding names. `grep` the name
   across code, compose files, yamls, launch profiles and tests, since a setting or a type is often read in more
   places than the finding knows. A finding that changes what the code writes (a format, a marker, a line, a
   frame, a footer) is followed to everything that reads that text back, in the engine, the web and the tests:
   framing an asked agent's answer also reached `ShownReport`, which relays it to a person, and the web chat's
   card that shows it. A part two users share is followed both ways, to every user, not only the one the finding
   imagines: F200's public eval pages shared the admin's assembly, and the brief asked about a site with only the
   public pages, but the real break was the code-review app, which names only the admin's and got a public page with
   nothing behind it. A finding that changes what a route answers (a status code, a reply's shape) is followed to
   every client that reads that answer: the web, the CLI, a peer server, a site's own fetch and their tests. A claim
   that a replay reproduces something is followed to the recorder that plays the call back (`RecordedTool`): a
   played-back tool never runs, so what it would have started (an asked agent's session) is not there. Read
   each with its lines. A file's size is counted as `FileSizeTests` counts it, blank and `//` lines left out, with
   the carriage returns of a CRLF checkout stripped first, or the count comes out wrong. Fetch `origin/main` first, note the commit the branch is at (`git rev-parse HEAD`),
   and check it again before the answer: a building session may commit while you read, and each claim then names
   the commit it was checked at. When the work is on Louis's machine, locate its GitHub plan page and the code folder.
   Then look for where the repo already
   solved the same question, such as a sibling that does it (`AddGuide()` for a catalogue): an answer that is
   already there is often better than every option given. When the finding is about what a running container or
   process sees (a mount, a user's rights, a folder laid over empty), look there too, free and by hand: `docker
   exec -u <the user the code runs as> <container> sh -c 'id; git status --short; ls -A <folder>'`, never a paid
   call. FX337 was found that way: inside the API's container, `git status` showed three tracked files deleted
   that no test had caught. A probe that needs a container or a volume of its own is a throwaway named for the
   finding (`fx350-probe`), removed when done, and checked gone with `docker ps -a --filter name=fx350` and
   `docker volume ls --filter name=fx350` before the answer is handed back. A throwaway program goes in a new
   folder in the session's scratchpad and is removed before the answer; if it can't be removed, the answer names
   its path. An agent under the read-only guard runs none of these probes: it names each, with its command, for the
   session to run, and runs only `docker ps` and `docker volume ls` itself. Each other check here that needs a shell
   (the fetch, `rev-parse`, `gh`, a size count) is done by the agent if its guard lets it, else taken from what the
   session put in its brief; one neither covers is named under what could not be confirmed, never guessed.
3. **Read our own rules.** The design rules (`.claude/rules/design-rules.md`) for the ADRs the options touch, then
   those ADRs themselves; the plan and its *Approved during the build*, so an option doesn't undo an earlier pick;
   the project's design doc. Name each rule an option would keep or break.
4. **Read the best practice for this kind of thing.** The tool's own docs first (Microsoft Learn for .NET, a
   package's own docs and repository, Claude Code's own docs for a finding about Claude's
   instructions); then how the platform itself solves it (.NET's builders, an SDK's samples);
   then the pattern catalogues for the shape (Refactoring.Guru, Fowler, Microsoft's .NET design guidelines). Note
   where the field's advice and our rules differ, and why ours win here when they do.
5. **Check each option's claims** against what steps 2 to 4 found. If the finding is already built, say so first,
   with where, and put the pick on what is left. Mark each claim true, false or unconfirmed. When the finding
   brings its own fix, as a review's finding does, check the fix as well as the fault: does it close the path the
   scenario shows, what does it leave open, and what else would it change? A probe that showed the fault is run
   again against the fix where that is free; an agent under the read-only guard names it for the session to run.
   An option that moves, renames or touches a file is held to ADR 0126's names, since "a touched file is always
   fixed": a method not named as a verb is a finding of its own (CL95, 2026-12-13).
6. **Ask whether it is a choice at all.** When our rules already settle it (an ADR, a design rule, a test that
   holds the rule) and every option the rules allow would change the same thing, it is a fix, not a choice, as
   `/put-a-finding` says of an answer already named. Say so, with the rule and its link, and give the claims
   checked and the paste block, with no three options and no card. In a batch, only the findings that are choices
   get options. A fix that needs a package, a new ADR or a new rule in one, or a paid run still goes to
   Louis on a card. So does an option that undoes an entry in a table or a list he approved, even inside a Draft
   plan, or changes an approved step's scope or done-when: what he approved is his to change.
7. **Recommend one**, or a better one the research turned up, or the recommended one with corrections. Say why
   it fits here and why each other option doesn't, each reason tied to something read.
8. **Write the block to paste into Rider**: a short quote that names the pick and every correction or extra test
   the building session needs, in its own words, so nothing depends on this thread. For a plan not yet built, it
   says what the plan's step must hold, so it fits before any code exists. When the change it recommends edits a
   file with uncommitted changes in the main checkout (`git status`), the block says so and asks Louis to commit or
   set them aside first: nothing can be staged around them without an interactive `git add -p`.
9. **Post the answer, then the card** (*Handing it over*), or, for a fix (step 6), the answer alone.

## The three layers

| Layer | What it answers | Where to read |
|---|---|---|
| The codebase | What is there today, where, and who else reads it | The code with its lines, `grep` across every kind of file, the tests |
| Our own way | Which of our rules each option keeps or breaks | `design-rules.md`, the ADRs, the plan's picks, `src/docs/CLAUDE.md`, project memory |
| The field | How this kind of thing is done well elsewhere | The tool's own docs, the platform's own source and samples, the pattern catalogues |

A recommendation that rests on one layer only is half an answer. When the layers disagree, say so.

## Checks

- Every claim the pick or the fix rests on is marked true, false or unconfirmed, and a false one is named with its file and
  line.
- Every outside source is linked and was read that day. Nothing is from memory.
- The ADRs an option would break are named.
- The paste block stands on its own, one for each finding.
- No probe container, volume or program is left, or the answer names its path.
- No code changed.

## Handing it over

Post the answer in plain words: the pick, then why, then what was checked, then the paste block, then the sources.
Then take the recommended option and say in one line what follows: the paste block goes to Rider, and the pick,
whose it was and why, goes under the plan's *Approved during the build*. A card with `request_decision` (where the
session has no such tool, the same options as a numbered list at the end of the reply, then wait) goes only for a
hard stop's choice, specialists who disagree, or a reversal of his pick: the options as Louis put them (corrected
where a claim was false), each with its pro and its con, the recommended one marked; when he taps, say what
follows. The skills line closes the reply.

A fix (step 6) is posted without the card, in this order: the rule that settles it, with its link, then the claims
checked, then the paste block, then the sources.

**Who runs it.** A session sends a finding to the agent that owns its domain in
[`/route-specialist-work`](../route-specialist-work/SKILL.md)'s table, such as the technical writer for a write-up,
briefed to follow this skill's layers and options; the `investigator` takes it only when no owner fits (Louis,
2026-12-19: "make sure findings go to the correct agent"). An owner under the read-only guard checks the code with
Read, Grep, Glob and the commands its guard allows, and takes the rest from its brief, as step 2 says.

**Run as a subagent**, the `investigator` agent (`.claude/agents/investigator.md`) started by a session building
the work, with a scratchpad named in its brief for what it downloads (the session that starts it names one every
time) and each probe named in its report for the session to run (step 2), it has no card to post and no
Louis to tap one, so its final report is the whole answer, in the same order: the pick, why, the claims checked,
the three options each with its pro and its con, the paste block, the sources; for a fix, the order above, with no
options. The session that asked carries it on. It takes the recommended pick (Louis, 2026-12-02, of unattended
work: "when you are stuck or have an finding delegate it to investigate finding then pick the one it chooses",
and 2026-12-20), names it in the commit and the plan's *Approved during the build*, and posts a card only where
step 4 says. A paid run, a new ADR or a new package it recommends still goes to Louis on a card.
So does a review finding whose only ways out reverse an approved answer or leave the finding unfixed: before a
merge each finding "is fixed or has his word to leave it", so "leave it" is weighed against that stop too.

**Several findings at once**, from one review or one brief, are answered one by one, each under its own heading
with its own claims checked and its own paste block, so the session that asked can act on one and leave another.
A choice gets its three options and its pick, and a fix the rule that settles it. Two that share a cause say so.
In a thread each choice that is Louis's (step 4) gets its own card, one at a time, as `/put-a-finding` holds; the
rest are taken and named. A finding the session that
asked settles while you work, because Louis picked it, is dropped: the report's first lines say which, and on whose
word, and the rest is answered in the light of that pick. Linked questions under one finding, which share one
design, keep their options apart but share one paste block.

**A follow-up**, sent back after Louis picked, opens with the picks it rests on, then corrects any earlier answer
of yours that a pick or a later finding showed wrong, with the corrected block, before anything new. Three options
go only to the questions the pick opened. Where an earlier block of yours placed code that is now built, read it
where it landed first: a check put after a slot it should guard, or a member in a file that has since filled, is
corrected before the new answer leans on it. A finding that reverses an approved pick mid-build names the pick it
reverses by its number, lists every built step it reopens and what changes in each, the paused or uncommitted work
it overturns, and the ADRs it amends, and goes to Louis on a card, never taken unattended.

## An example

CL81, 2026-12-01. Rider asked how the MCP server's transport moves from `MCP_TRANSPORT` to `Mcp:Transport`, and
recommended a throwaway `Host.CreateApplicationBuilder` to read it ahead, claiming it "loads the same sources in the
same order as both real builders". The codebase layer found `McpHost.CreateBuilder` and the `mcp-http` launch
profile setting `ASPNETCORE_ENVIRONMENT`. Our layer found ADR 0049, so no alias for the old name. The field layer
found Microsoft's configuration doc: the web builder reads `ASPNETCORE_`-prefixed host settings, the generic one
doesn't. So the claim was false. The answer kept Rider's pick, added two corrections (profiles set
`DOTNET_ENVIRONMENT`, and a check after the real builder that stops on a mismatch), gave a paste block, and put the
corrected option first on the card. Louis picked it.

## References

- [`/put-a-finding`](../put-a-finding/SKILL.md), for a finding Claude raises itself during work
- [ADR 0049](../../../src/docs/adr/0049-nothing-is-compatible-before-a-sale.md),
  [ADR 0055](../../../src/docs/adr/0055-keep-it-simple.md), [ADR 0074](../../../src/docs/adr/0074-the-folders-say-what-ships.md),
  the ones this skill's first findings rested on
- [Refactoring.Guru](https://refactoring.guru/design-patterns), [Fowler's catalog](https://martinfowler.com/eaaCatalog/),
  [Microsoft's .NET design guidelines](https://learn.microsoft.com/dotnet/standard/design-guidelines/)
- Anthropic, [Skill authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices),
  for the description and the test jobs first
