# CL79 The engine, one way in and one job each

![CL79: an engine made only through its builder, its parts as one object, and its constructor putting in order what three classes set up](diagrams/CL79-engine-one-way-in-overview.svg)

> **Plan, approved by Louis on 2026-11-30** ("finish unattended"). A cleanup, on `refactor/CL79-engine-one-way-in`, six steps and one pull
> request to `main`. F41.2 waits on its branch until this merges, its step 8 stashed.

## Context

**What Louis asked.** On 2026-11-30, pasting the body of `AgentEngine`'s constructor in the middle of F41.2: "we
should cleanup this mess", "now". His pick of three, "Both: one way in, one job each": the builder becomes the only
way to make an engine, its parts one object (Fowler's Introduce Parameter Object), and the constructor's body split
by concern (Fowler's Extract Class).

**What is there today.** `AgentEngineBuilder` (F97.1, his pick on 2026-11-26) names each of an engine's optional
parts with a call, but the constructor it calls still takes all sixteen as optional parameters, and 50 call sites call
it directly: the orchestrator's program and test files across core's, the hosts', the packs' and the packages'
tests. The constructor's body does five jobs one after another: the tool search and which tools wait to be found
(F97.3), the skills' wiring (three script runners, the library, the door, making, reload and the user commands,
F97.1), the guards and the turn's pipeline, the turn runner, and registering the engine's own tools.

**What was read.** The constructor and the builder (`AgentEngine.cs`, `AgentEngineBuilder.cs`), the 50 call sites
(`new AgentEngine(` across `src/`, `demos/` and `packs/`), the folders the new types go in, counted against
`FolderSizeTests`' six, and Fowler's catalog for
[Introduce Parameter Object](https://refactoring.guru/introduce-parameter-object), Extract Class and Replace
Constructor with Factory Function.

## Design

The engine keeps every behaviour it has; only where its parts come from and who sets them up moves. Three steps split
the body, two move the callers to the builder, and the last makes the builder the only way in.

![CL79: the interface design](diagrams/CL79-engine-one-way-in-interface-design.svg)

The architecture, communication and objects pictures are left out: no project, host or call between them changes,
and the engine holds the same objects, only built by its own helpers.

### Namespace map

| Type | Folder | Namespace | Step |
|---|---|---|---|
| `EngineSkills` (new): the runners, the library, the door, making, reload, the commands | `src/engine/LouisAgent.Core/Agent/EngineTools/` | `LouisAgent.Core.Agent.EngineTools` | 1 |
| `ToolSearchSetup` (new): the deferral and the provider's search | `src/engine/LouisAgent.Core/Agent/EngineTools/ToolSearch/` | `LouisAgent.Core.Agent.EngineTools.ToolSearch` | 2 |
| `AgentEngine` (changed) | `src/engine/LouisAgent.Core/Agent/` | `LouisAgent.Core.Agent` | 1, 2, 5 |
| `AgentEngineParts` (new): the builder's parts as one record | `src/engine/LouisAgent.Core/Agent/` | `LouisAgent.Core.Agent` | 5 |
| `AgentEngineBuilder` (changed) | `src/engine/LouisAgent.Core/Agent/` | `LouisAgent.Core.Agent` | 5 |
| The 50 call sites | the orchestrator, and core's, the hosts', the packs' and the packages' tests | as their folders | 3, 4 |

### What is reused

The builder as it is, its calls unchanged; `OwnTools`, `ToolDeferral`, `TurnRunner` and `ChatPipeline` as they are.
No package is added.

## Steps

A refactoring that changes no behaviour has no new test first: the tests there already hold it, and they pass before
and after each step, unchanged (`/do-a-step`). Each step runs core's tests and, from step 3, every project it touches.

1. **The skills' wiring, its own class.** `EngineSkills` sets up the three script runners, the library made when
   first used, the door, making, reload and the user commands; the constructor asks it for what it registers.
2. **The tool search, its own class.** `ToolSearchSetup` holds the deferral and the provider's search: it wraps the
   model before the pipeline is built, and decides, once the tools are in, which wait and whether `FindTool` joins.
3. **Core's tests through the builder.** Every `new AgentEngine(` in core's tests becomes
   `AgentEngine.CreateBuilder(...)` with the parts it named; nothing they assert changes.
4. **The rest through the builder.** The orchestrator's program, and the hosts', the packs', the telemetry's and the
   packages' tests.
5. **One way in.** `AgentEngineParts` carries the builder's parts; the constructor turns internal and takes it, so the
   builder is the only way to make an engine. Core's `CLAUDE.md` says to build another agent on core through the
   builder.
6. **The docs and the close.** Core's design doc, the write-up, the records, and this plan folded.

## Verification

Core's tests and the tests of every project a step touches, after each step; the full suite of unit tests before the
pull request, with `main` merged in. No paid run.

**Done when:** no code outside the builder calls the engine's constructor, which is internal and takes one parts
object; the constructor's body only puts in order what `EngineSkills`, `ToolSearchSetup`, the guards and
`TurnRunner` set up; and every test passes unchanged in what it asserts.

## Concepts

Code a person can maintain, skill 18: a constructor that reads as a short list of steps, and one way to make a thing,
so a new part is named in one place. The refactorings are Fowler's, each held by the tests already there.

## Approved during the build

**2026-11-30, the plan approved.** Louis: "finish unattended". The six steps are built without a stop between them,
pushed and merged on green; a design choice goes to him on a card.

---
[Plans](README.md) · Related: [ADR 0034](../adr/0034-code-a-person-can-maintain.md) · [ADR 0055](../adr/0055-keep-it-simple.md)
