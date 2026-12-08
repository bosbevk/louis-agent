# 0075. Test what you touch

**Status:** Accepted · **Date:** 2026-11-04 (Louis: "we do not have to run every test each time we do something we only
test what we touch cause we have alot of unit tests", "we should make an ADR") · **Recorded:** 2026-11-04 ·
**Amended:** 2026-12-08, Louis's pick "Rules whole, when in skill" over matching the skills' trigger here and over
leaving the four named tests: the repo-wide rules run whole, and when is `/do-a-step`'s

## Context

The unit suite has passed 5,000 tests across 25 projects. A habit had grown of running all of it before showing every
step, because `LouisAgent.Core.Tests` holds rules that read the whole repo. Each run takes minutes and rarely finds what
the touched project's own tests didn't.

## Decision

- **While working, run the test projects the change touches.** That is the step's own project, and the project that tests
  anything it changed.
- **Also run the repo-wide rules in `LouisAgent.Core.Tests`, whole, with no filter.** They read the whole repository, and
  some are ratchets that fail when a listed file is fixed in passing, so a filter of named rules misses one. When a step
  reaches them is in `/do-a-step`.
- **The whole solution still runs before a pull request**, and CI runs all of it on every one.

## Consequences

- A step is shown sooner, and its explanation says which tests ran.
- A break outside the touched projects can wait until the run before the PR. CI catches what that run misses, so it never
  reaches `main`.

## Links

[0014](0014-test-first.md) · the [finish-a-step](../../../.claude/skills/finish-a-step/SKILL.md) skill

---
[Docs index](../README.md) · Related: [Write and run tests](../guides/write-tests.md) · [ADRs](README.md)
