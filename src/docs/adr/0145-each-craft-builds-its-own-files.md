# 0145. Each craft builds its own files

**Status:** Accepted · **Date:** 2026-12-19 · **Recorded:** 2026-12-19 (CL103, Louis's picks of that day) · **Builds on**
[0052](0052-edit-never-script.md)

![0145 at a glance: each craft builds its own files, another craft reviews them, a guard holds the paths, and the main session never writes the work](diagrams/0145-each-craft-builds-its-own-files.svg)

## Context

Until now one generic agent, the implementer, built every step, whatever its craft: C#, Razor, a prompt, a doc.
On 12 December 2026 Louis put the rule that it left the main session in these words: "you will never implement the
code but hand it off to the implementer". That kept the session that talks to Louis from writing the work, but it left
two things open. The one builder wrote files it knew little about, and nothing but its own instructions kept any agent
from staging a commit, writing outside its job or starting on the wrong model.

The pattern that fits is the one Anthropic calls orchestrator-workers: one agent that routes and checks, and workers
that each do one kind of job. Beside it sits an evaluator that is never the one who built the work. Here the main
session is the orchestrator, a builder is the one worker for a craft's files, and a reviewer of another craft reads
what the builder made. The second idea is least privilege: an agent gets only the access its job needs, so a builder
of docs has no business writing C#, and a reviewer has no business writing at all.

A rule written in a prompt is a wish, since an agent may not read it or may read it wrong. So the rule is held by
guards, small scripts that Claude Code runs before a tool call and that can refuse it. The guards are Claude Code hooks
on Louis's machine, extra safeguards. They don't run in a cloud thread or in Codex. A guard that held the paths but not
the guards' own files would have a hole: a builder could rewrite the settings file that names the guards and switch
every one off while it ran. So the same decision says who may change a guard.

## Decision

**Each craft builds its own files.** A builder writes only the files of its own craft, and the builder of what a file
describes writes it. Another craft reviews it, read-only. No agent commits or pushes. A guard holds each builder to
its paths, and only the software engineer changes a guard, with a boundary review each time. The main session never
writes the work. It saves each owner's draft word for word, records Louis's picks in his words with the date, and keeps
each step's record.

This binds the Claude Code agents that build louis-agent, and nothing about how the product's own agents run.

## Consequences

A step now names the builder of its craft, and a step that spans two crafts, such as a tool's C# and its line in a
skill, names both. The cost is more agents to keep in step: a builder's paths, a guard's lists and the routing table
each say who may do what, so a test holds them equal rather than leaving them to drift.

The guards hold less than they seem to. A builder's write through a shell still passes the path guard, so the diff the
session reads and the reviews stay the second line. No guard judges the main session, which must keep committing, so
that it never writes the work rests on this decision and on Louis's reading of its diffs. And because the guards run only
where Claude Code runs them on Louis's machine, a cloud thread or Codex is held by the instructions alone.

## Links

- [ADR 0052: edit, never a script](0052-edit-never-script.md)
- Anthropic, [Building effective agents](https://www.anthropic.com/engineering/building-effective-agents):
  orchestrator-workers, routing and evaluator-optimizer; Claude Code, [Hooks](https://code.claude.com/docs/en/hooks):
  a hook can refuse a tool call and sees which agent made it; read 2026-12-19
- CL103, [issue 225](https://github.com/bosbevk/louis-planning/issues/225); `.claude/agents/`, `.claude/hooks/`

---
[Docs index](../README.md) · Related: [Architecture](../architecture/README.md) · [ADRs](README.md)
