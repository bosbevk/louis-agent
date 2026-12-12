---
name: fix-a-bug
description: Fixes something that broke, from its first commit to its record. Use when a bug is found or reported, when Louis asks for a fix, or when an FX id is given or needed. Holds the fix's branch, the test that reproduces the bug, proving the cause, bundling small fixes, and the list a fix finishes by, with its rows.
---

# Fix a bug

A fix repairs something that didn't work, and leaves a record that the next person finds by the error they see.
Four stops come first.

1. **A fix is on its own branch from its first commit**: `fix/FXnn-short-name`. Louis, 2026-10-29: "this fix
   should have been on branch fx26". Make the branch before the plan or the first step is committed. A cloud
   thread works on the one branch it was given (`/ship-it`).
2. **The test that reproduces the bug comes first, and you see it fail** (ADR 0014). Then the fix.
3. **The cause is proved, not guessed.** Search the web first: the exact error, the issue tracker of the library
   or the tool it comes from, and its docs, since someone may have met it before. What you find is a lead, and
   the test still proves it. The record says how it was found, with the link.
4. **Never rewrite pushed history to move a fix.** If its first commits went onto the wrong branch, ask Louis where
   it goes from here.

## Where the branch starts

- **From `main`**, after a fetch, when the broken code is on `main`.
- **From the feature branch's tip**, when the code it fixes exists only on a feature branch that is not merged.
  The fix then merges back into that feature, or into `main` after it.
- **Not clear which: ask Louis**, with `/put-a-finding`. Where an earlier fix was built is not a rule to copy.

## Small fixes share a branch

Louis, 2026-11-08: "can we start bundling small fixes". A batch of small fixes shares one branch, such as
`fix/FX94-96-site-touches`, and one pull request. Inside it every fix keeps its own commit, its own FX id, its own
rows in the work log and, once done, in the fixes table, and its own test.

A fix goes alone when it changes behaviour people depend on, or when it needs its own deploy to check.

## Starting it

1. **Its id** is `FXn`, the next number, in the order the problem was found. Fetch first, since `main` may have
   taken a number. Check GitHub Issues for the ids already in use.
2. **An open fix has one row in GitHub Issues**, with its status. A fix that removes a known limitation names it.
   Keep the symptom as it was seen, the exact error, for the completed task's record.
3. **Its detail page** in the private planning repository, with *Symptom* (what was seen, with the exact error), *Cause*
   (proved, and how it was found), *Fix* (what changed and why this way), *Tests*, *Confirmed* (the real run that
   shows it works). A fix that is found and finished in one pull request is folded at once, by step 5 of the list
   below, so its row is what is left.
4. **A plan**, only when the fix takes more than one step. Use `/plan-a-feature`.

## Building it

Each step is built with `/do-a-step` and finished with `/finish-a-step`. Its commits are
`fix(fx14): what changed`.

**A failure seen only on CI is reproduced where it broke** before it is fixed. A scratch container from the SDK's
image is not the runner: it lacks what a real host has, such as Docker's own root-only `/var/lib/docker`. Lay in
what the failure touches (`docker run --tmpfs /var/lib/docker:mode=0700,uid=0 …`) and see the test fail there on
CI's own error. A fix is never pushed only to see whether CI turns green.

## Finishing a fix

In the commit that fixes it, or the one right after:

1. **The fix record:** close its GitHub issue and mark the board item Done, set its completion date, symptom, cause, tests and commit.
   Fill in *Fix*, *Tests* and *Confirmed* on its related the private planning repository page, if it has one.
2. **Limitations:** if the fix removes a known limitation, update the private planning repository page *Work log · Known limitations*.
4. **Docs:** the design doc and the how-to of every project the fix touched, read against the code as it is now, and
   a picture that no longer shows it redrawn from its JSON ([Draw a diagram](../../../src/docs/guides/draw-a-diagram.md)); anything
   the fix changes for users (settings, MODELS, SETUP); the
   [feature catalogue](../../../src/docs/catalogue/README.md)'s row when the fix changes what a feature does, how
   far it is built or where it lives; and an [ADR](../../../src/docs/adr/README.md) if the fix made a lasting
   decision (FX1's append-only rule is [0008](../../../src/docs/adr/0008-history-is-append-only.md)).
5. **Fold and delete** (Louis, 2026-10-29): the fix's row in the fixes table keeps its exact symptom (the error as
   it was seen) and its cause in a sentence, so a search for the error still finds it; a fix writes no lesson
   (Louis, 2026-12-03: "this is not needed"); anything lasting about the code goes into its project's design doc;
   then the fix's doc and its plan are deleted.

## Then

`/ship-it`. `main` is merged in and the full suite of unit tests passes before the pull request.

## An example

FX204. The symptom, as Louis saw it, was an unhandled `NullReferenceException` in the browser's console during
the free-website entry. The cause was proved by reproducing it: a fake model that streamed at a person's pace
showed the crash at `AgentBar.razor` line 20, and a test written for that order of events failed. After the fix,
its row in the fixes table keeps the exact error and the cause in a sentence, and the work log has its row.

## References

- [ADR 0014: test first](../../../src/docs/adr/0014-test-first.md)
- GitHub Issues and the private planning repository, the system of record for fixes and their details
