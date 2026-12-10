# 0134. An eval is one file of conversations, and the old evals are gone

**Status:** Accepted · **Date:** 2026-11-22 · **Recorded:** 2026-11-22 · Supersedes
[0022](0022-benchmarks-recorded-from-the-protocol.md), [0029](0029-simulations-in-csharp.md),
[0047](0047-protocol-v2-one-event-contract.md), [0056](0056-a-check-is-a-catalogue-entry.md),
[0058](0058-an-eval-is-a-folder-of-files.md), [0059](0059-an-identity-ships-readers-not-checks.md),
[0061](0061-evals-grow-from-use.md), [0062](0062-the-studio-writes-what-git-keeps.md) and
[0073](0073-packs-reference-no-evals.md) · Amended by [0143](0143-a-run-records-what-it-was-measured-on.md)

![An eval is one file of conversations beside the identity it proves: facts told in code, criteria a judge marks, a person's flip, run over the sessions API](diagrams/0134-an-eval-is-one-file-of-conversations.svg)

## Context

Nine ADRs built the old evals. An eval was a folder of files with its readers and checks (0058, 0059), found by
type through a check contract of its own (0056). A runner wrote a protocol of events (0047) that the API recorded
into MongoDB (0022), and a studio in the admin wrote drafts back to git (0062) and grew evals from use (0061). It
worked, and it was large: a harness, a protocol, a contract, a runner, a studio's API and its pages, for three evals.

Louis, 2026-11-09: "we can redesign and throw everything away, I do not like the evals how we do it", "it is not
simple, the idea is too make it simple and user friendly and have an elegant back end design that still works", and
"we cannot have 23000 lines of code for something simple". His bar that day: someone who has never seen the code
writes an eval in five minutes, and a run's result is understood at a glance. On 2026-11-22 he picked to delete
the old evals first, before anything new is built, and to record the new shape here.

## Decision

An eval is one file of conversations, and the old evals are gone.

- **Today's evals are deleted whole, and nothing is ported.** No stored run is moved, since nothing we store is
  kept compatible before a sale ([ADR 0049](0049-nothing-is-compatible-before-a-sale.md)).
- **An eval is one `{name}.eval.json` beside the identity it proves.** It holds conversations, a conversation holds
  turns, and each turn has its own facts and criteria.
- **A fact is told in code**, from a closed list parsed once into an enum. Everything else is a criterion, which one
  model judge marks yes or no with a reason, one call per criterion.
- **A conversation passes only when every fact and every criterion of every turn is met, in every repeat.**
- **A person corrects the judge by flipping a mark.** There are no label files and no percentage of agreement.
- **A flip is kept on its mark, and a re-grade or a replay carries it where the criterion's words and the agent's
  answer are the same.**
- **A re-grade is a new run made from a run's stored answers:** facts told again, a mark kept where the criterion
  and the answer are the same, the judge asked only for the rest, and its answers added to the live run's recording,
  so a replay plays them back.
- **The eval part is a library a site's own API maps.** A run asks the agent over the sessions API, like any app.
- **An eval file is read through the same file providers as the prompts.**
- **Two rules carry over.** A pack and an identity reference no eval project, as 0073 said, so either can follow
  the engine into a package alone. And a live run waits for Louis's go, as 0029 said, since it spends money.
- **The file's shape is said once, in its records:** the schema is generated from them, and the reader refuses a
  wrong file at its first fault. What code can't tell for certain is a criterion, so closeness of meaning is never a
  fact.
- **A run is kept as one file in the site's data folder, behind a repository,** and what is kept is what the API sends
  and the page draws.
- **A live run records as it goes, the judge's answers too,** so a replay is a whole run that costs nothing, and a
  recording that no longer answers stops the replay.
- **A public page shows only a run published with its site** (amended 2026-12-10, F200). A person picks the run and
  copies it into the site's own files with a note of the commit it ran on and why it was picked, and it is published
  only once a check in code finds nothing in any field that a stranger shouldn't read: a key, an e-mail address
  outside `example.com`, a path on someone's machine, or a person's note on a flip. The page says it is a published
  snapshot, not a live test, and offers no flip. A run is a working record of everything the agent read and did, so
  nothing reaches a visitor that a person and the check haven't both passed, and no public route reaches the runs
  the admin keeps.

## Consequences

- A site's API runs its agents' evals through `LouisAgent.Api.Evals` (F126.3.1); the admin has no Evals page until
  F126.3.2. The first new evals are written in F126.5.
- The framework's site keeps the evals family in its place among the five, with no project under it, and says the
  evals are being rebuilt.
- What the old shape held is in git, so a later child copies back what it needs, such as the session client, with
  its test first.
- The nine old ADRs stay readable, each pointing here, and none is edited beyond its status line.

## Links

- F126, F126.1, F126.2, F126.3.1, F126.4, F200; [ADR 0049](0049-nothing-is-compatible-before-a-sale.md), nothing is compatible before a sale;
  [ADR 0011](0011-prompts-are-content.md), prompts are content
- Michael Nygard, [Documenting Architecture Decisions](https://cognitect.com/blog/2011/11/15/documenting-architecture-decisions):
  a decision that is replaced stays, marked superseded

---
[Docs index](../README.md) · [ADRs](README.md) · Related: [0049](0049-nothing-is-compatible-before-a-sale.md) · [0029](0029-simulations-in-csharp.md) · [0073](0073-packs-reference-no-evals.md)
