---
name: put-a-finding
description: Sends a choice to the specialist that owns its domain for three researched options and a recommendation, then takes the recommended one and names it; only a hard stop's choice, or specialists who disagree, goes to Louis on a card. Use whenever work turns up something the plan or the brief doesn't settle, such as a design point, how to shape a class, a package, a rule that clashes with the ask, a layout or naming question, or a test that can't be written as asked.
---

# Put a finding

A design choice is never the session's own guess: a specialist researches it, and its recommendation is taken and
named (Louis, 2026-12-20: "just choose the reconmened option from the specialsists"). Four stops come first.

1. **Don't choose before the research.** Send it to its owner first. The session then takes the owner's recommended
   option itself, except where stop 2 or 3 says the choice is Louis's. Nothing that depends on the choice is built
   first.
2. **Louis decides these, on a card, and waits for his pick.** A new package. A new ADR, or a new rule in one. A
   paid run. A reversal of one of his picks or of an entry he approved. A change to an approved step's scope or
   done-when. A finding where the owning specialists disagree and the investigator can't settle it. Each on its
   own card, with three options, the recommended one first.
3. **Never add a package before asking.** Louis: "when choosing a package ask me first as a rule give me three
   options pros and cons". That holds for a test project's package too. Never `dotnet add package` first and ask
   later.
4. **Research first, by its domain's owner.** A finding put without research is a guess. Every
   finding, in a plan, a step or anything else, goes first, without being asked, to the agent that
   owns its domain in [`/route-specialist-work`](../route-specialist-work/SKILL.md)'s table, such as the technical
   writer for a write-up, and to the `investigator` agent only when none fits (Louis, 2026-12-19: "make sure
   findings go to the correct agent"). Its recommendation is the first option, taken as the pick unless stop 2
   says it is Louis's, and its brief says to
   follow `/investigate-a-finding`'s layers and options. The session fetches `origin/main` first and puts into the
   owner's brief the commit it read, the git facts, the plan's text and any probe's result, since an owner may not
   fetch or start a probe; the owner reads the code and holds the rules and field layers. The repo may already
   hold the thing you were about to build, and then the first option is to use it. Start it on the model and
   effort the finding's difficulty names (*Which model investigates it*), both passed and said in its brief with
   the reason.

## Is it a finding?

**Yes:** a design point. How to shape a class, pick an implementation or hold a rule. Any package. A rule that
clashes with the brief. A layout or naming question. A test that can't be written as asked.

**No:** a mechanical call, such as a local variable's name or a test's wording.

**Already picked:** when an ADR or the plan already names the answer, say so first, with its link, and build that.
A package still waits for his yes: the one he picked goes first, marked as his earlier pick, and each other option
says which ADR it would change.

**Not this skill's:** a finding Louis brings to be checked, such as Rider's options pasted into a thread. That is
`/investigate-a-finding`'s, which researches the code, our rules and the field before it recommends.

## How to put it

The order matters. The research comes before anything is said, so the recommendation rests on it.

1. **Research first.** Before you write a word to Louis:
   - Read the code for what is there already, and how the repo solved the nearest problem.
   - Read the design rules (`.claude/rules/design-rules.md`) and each ADR the choice touches, so no option breaks
     a decision already made without saying so.
   - Look up the patterns that fit, on the web that day: Refactoring.Guru, the Gang of Four, Fowler, Microsoft's
     .NET guidance. Never the first pattern that comes to mind.
   - For a package, read its own page and its repository that day: its licence (MIT, Apache or BSD preferred),
     how it is maintained (its last release, whether the repository is archived), the platforms it runs on, its
     size, and how well it fits. This holds for a package that is only one of the three options too: a card once
     offered Tmds.LibC as "Linux and macOS" from memory, and its pages said glibc Linux only, archived in 2025.
   - For anything else outside the repo, such as a platform's rule, a price or how others do it, read the source
     itself that day.

   Nothing in a finding comes from memory. What you could not find out, say so. A page that refuses is not asked
   again: try another source, and say which page could not be read. A value that came only from a search result
   is written with that source, never as settled.
2. **Say what you found**, in plain words: what it means first, then what in the code makes it a choice.
3. **Give three options, and explain each one.** An option is not a label. For each, say:
   - what it is, with its pattern named in plain words
   - how it would work here, in this code
   - what it changes
   - what it costs
   - where the research found it, so Louis can look
4. **Recommend one, from the research.** Put it first. Say why it fits this case better than the other two, and
   name what you found that points to it. A recommendation with no reason from the research is a guess.
5. **Take the pick, or wait for his.** For an ordinary design finding, take the owner's recommended option and say so
   in the reply: the pick, whose recommendation it was and why. No card. For a stop 2 finding, put one card with
   three options, the recommended one first, and wait for his pick.

## Which model investigates it

The investigator names no model or effort of its own, and a domain owner's brief names them the same way. The
session that starts it picks both by how hard the finding is, the way a step's builder is picked, and the
brief's first line says which and why (Louis's pick, 2026-12-13, of three: a table, always Opus at high, or Opus
with medium for a finding marked simple). The pairs follow
[route-specialist-work's rule](../route-specialist-work/SKILL.md#which-model-and-effort-each-start-gives).

| The finding | Model and effort |
|---|---|
| Only finding and listing: where a name is used, a count, whether links and names hold, what a test run says | Haiku 5.5, high |
| A name, a layout, a doc's wording or where a section of the docs goes, that touches no code path, even where a docs rule governs it | Sonnet 5.5, medium |
| A plain bug or a test set, with nothing from the next row | Sonnet 5.5, high |
| A claim about what code does, the engine, a design choice, money and limits, concurrency, storage, keys, sign-in, a boundary, a hard test, a choice an ADR or a design rule would have to change, a review's finding, a package, or a choice that changes a plan he approved | Opus 5.5, high |
| Any finding, only on Louis's yes to the guard's ask | Fable 5.2 |

A finding with more judgement than a plain bug and nothing from the Opus high row takes Opus at medium. One you can't
place takes Opus at high: how hard a finding is often shows only once it is investigated, and three of four in CL81
that looked small rested on a false claim. An answer a lighter pair got wrong, or one resting on a claim it couldn't
check, goes to the next pair up before it reaches a card, never back to the same one.

## What Louis has already said he prefers

Offer these first, where they fit.

- **Reuse before building.** Louis, 2026-10-13: "use 3rd party over creating our own. Only create our own if there
  is no third party to fulfil our needs". And before a package, what the repo already has.
- **A choice about a look is made by looking.** Build the options as real pages he can open, not as descriptions,
  and put it to him on a card: only his eye says which looks right, so a specialist's pick doesn't stand in.

## After the pick, his or the specialist's

- **Name the pick** in the commit and in the explanation of the step, with what it was chosen over and whose
  recommendation it was. A pick taken from a specialist is also written in the plan's *Your answers* (while the plan
  is a draft) or *Approved during the build*, with the date, the owner and its reason. The class's
  `<remarks>` say what the code is and why, never who picked it or what lost (ADR 0050).
- **If it changes an approved plan**, add it under the plan's *Approved during the build*, with the date and whose
  pick it was. A specialist's pick may go there when it leaves an approved step's scope and done-when as they are;
  one that changes either, or reverses a pick of his, is his, on a card.
- **If later work must follow it**, it wants an ADR. Propose the ADR in a few lines, the rule and its reason, and
  wait for his yes. No ADR is written without it.

## An example

Moving Orbi's free-website entry out of its voice. The research came first: ADR 0114 and the measure behind it
showed that a model reads an on-demand skill only when it thinks of it. Three options came back. The start
stays in the voice and the rest is read on demand (recommended). The whole entry is always loaded. The whole entry
is on demand. Each said what it changes and what it costs, and the recommendation named the finding it rested on:
Louis's rule that the form comes first, with nothing before it. Today the session takes the first option, and the
commit and the plan say so; it is a card only when a package, an ADR, a paid run or a split between owners is in it.

## References

- [Refactoring.Guru](https://refactoring.guru/design-patterns), the Gang of Four's *Design Patterns*, Fowler's
  [catalog of patterns](https://martinfowler.com/eaaCatalog/), and Microsoft's
  [.NET design guidelines](https://learn.microsoft.com/dotnet/standard/design-guidelines/)
- [ADR 0050: summaries like a person](../../../src/docs/adr/0050-summaries-like-a-person.md), where a pick is named
- [The design rules](../../rules/design-rules.md), read before the options, and
  [ADR 0030](../../../src/docs/adr/0030-build-or-adopt.md), use what exists before building
