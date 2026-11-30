# CL80 A clean engine factory

![CL80: the host fills one record of shared parts, the factory checks, caches and hands off, and a builder makes one profile's engine](diagrams/CL80-a-clean-engine-factory-overview.svg)

> **Plan, approved by Louis on 2026-11-30** through his two picks below and "finish unattended". A cleanup, built
> inside F41.2's pull request on `feature/F41.2-approval-per-effect-in-the-chat`, before F41.2's step 9. Four steps.

## Context

**What Louis asked.** During F41.2's step 8, which gave `AgentEngineFactory` the host's approval policy: "we should
clean up this factory, factories should be clean", then "now". His picks: CL79's shape, "with one refinement: don't
automatically make every extracted responsibility a class. Keep the design proportional to what each responsibility
actually does", and "Inside F41.2's PR".

His design, in his words: "AgentHost assembles dependencies → AgentHost passes one parts object →
AgentEngineFactory manages reuse → a dedicated builder constructs an engine for a profile." Four decisions: a
parameter object, not another builder ("ADR 0137's one-builder rule applies to constructing the engine, not
necessarily every internal service"); the profile's engine built by `ProfileEngineBuilder` through
`AgentEngine.CreateBuilder()`, without the factory's cache or checks; the size estimate a class "only if it has a
real responsibility"; the host's questions (available toolsets, roles, LLM profiles) kept in the factory "for now".
And what to protect: "The existing cache key and equality semantics. The behaviour when two requests arrive
concurrently. Whether failed engine construction leaves a cache entry behind. Whether engines share dependencies or
accidentally share mutable state. The lifetime and disposal ownership of cached engines." With: "test the factory's
existing caching and concurrent request behaviour before changing its structure."

**What is there today.** `AgentEngineFactory` (274 lines) takes fifteen constructor parameters into fourteen
fields. `GetOrCreate` checks a request (the role's file, the LLM profile, a lookup agent's tool), then asks
`EngineCache` for the profile's engine; `Build` makes it through the engine's builder, fifteen calls, then works out
the profile's text and a size estimate (four characters a token) for one log line. `AgentHost` builds it in two
places, and twelve tests do. `EngineCache` keeps each engine as a `Lazy<AgentEngine>` built outside its lock, and a
`Lazy` that throws keeps its exception, so a failed build stays cached and the next request for that profile throws
the same error without building again. That is today's behaviour, and step 1 pins it as it is.

**What was read.** `AgentEngineFactory.cs`, `EngineCache.cs`, `ProfileKey.cs`, `AgentHost.cs` and the factory's
tests; Fowler's Introduce Parameter Object and Extract Class, as in CL79.

## Design

The factory becomes the coordinator: it checks a request, keeps one engine per profile, hands the build to the
profile builder, and answers what the host can offer. Nothing a caller sees changes but how the factory is made.

![CL80: the interface design](diagrams/CL80-a-clean-engine-factory-interface-design.svg)

The architecture, communication and objects pictures are left out: no project, host or call between them changes.

**The size estimate stays code, not a class.** It is a few lines: the profile's text, and the prefix's characters
divided by four. It moves with the build into `ProfileEngineBuilder`, which logs the profile it built.

### Namespace map

| Type | Folder | Namespace | Step |
|---|---|---|---|
| Baseline tests of the factory's cache | `src/tests/engine/LouisAgent.Core.Tests/Hosting/` | `LouisAgent.Core.Tests.Hosting` | 1 |
| `ProfileEngineBuilder` (new) | `src/engine/LouisAgent.Core/Hosting/Engines/` | `LouisAgent.Core.Hosting.Engines` | 2 |
| `AgentEngineFactoryParts` (new) | `src/engine/LouisAgent.Core/Hosting/Engines/` | `LouisAgent.Core.Hosting.Engines` | 3 |
| `AgentEngineFactory`, `AgentHost` (changed) | `src/engine/LouisAgent.Core/Hosting/` | `LouisAgent.Core.Hosting` | 2, 3 |
| The twelve tests that make a factory | core's, the API's and the framework identity's tests | as their folders | 3 |

### What is reused

`EngineCache` and `ProfileKey` unchanged, the engine's builder, and the record pattern of `AgentEngineParts`. No
package is added.

## Steps

1. **The baseline.** Tests that pass on today's factory and must pass unchanged after: the same profile in any order
   or case is one engine; twenty requests at once for one profile build it once; a build that fails is kept, and the
   next request throws the same error without building again; two profiles' engines are different objects with
   their own tools, sharing the instance's ledger; an engine the cache dropped keeps working for whoever holds it.
2. **One profile's engine, its own class.** `ProfileEngineBuilder` makes the engine for a resolved profile from the
   instance's shared parts through `AgentEngine.CreateBuilder()`, and logs its size; the factory hands it the build.
3. **One parts record.** `AgentEngineFactoryParts` carries what every engine shares; `AgentHost` fills it, and the
   factory's constructor takes it; the twelve tests move.
4. **The docs and the close.** Core's design doc, the write-up, the records, and this plan folded.

## Verification

Step 1's tests and the factory's own pass unchanged after steps 2 and 3; core's, the API's and every touched
project's tests after each step; the full suite before the pull request. No paid run.

**Done when:** the factory's constructor takes one parts record and its body only checks, caches and hands off;
`ProfileEngineBuilder` makes every engine; the baseline tests pass unchanged.

## Concepts

Skill 20, extensibility: the composition root assembles, a coordinator reuses, a builder constructs. Skill 18,
testing and shipping: characterisation tests before a refactor, for the behaviour no test held yet.

## Approved during the build

**2026-11-30, the plan approved** by Louis's picks above, built unattended.

**2026-11-30, the defaults composed.** Louis asked whether the two parts records, which share eight parts, could share
an interface. His pick, "Compose: defaults record": `AgentEngineFactoryParts` holds one `AgentEngineParts` as
`EngineDefaults`, beside what only the factory needs, and `ProfileEngineBuilder` starts from it with `with` and hands
the whole record to the engine's builder. "An interface would describe the overlap without actually eliminating the
duplicated property declarations." His safeguards: "EngineDefaults must be a complete, valid default configuration";
"Profile resolution must explicitly override the five profile-controlled parts while retaining the other three. Add
tests for both sides of that boundary"; "The copied record must not imply copied ownership." And on visibility, his
pick "Keep both internal": both records and the factory's constructor stay internal, a host gets its factory through
`AgentHost`, and the three test projects that make one (`LouisAgent.Api.Testing`, `LouisAgent.Api.Tests`,
`LouisAgent.Identities.Framework.Tests`, none packable) join core's `InternalsVisibleTo`. The record is built before
the profile builder, since the builder reads it.

**2026-11-30, the defaults whole at the source.** Louis, of `ProfileEngineBuilder(parts, defaults, context)`: "why have
both there when factory contains the other". His pick, "Host completes defaults": `AgentHost` opens the recordings
store and its clock and puts them in `EngineDefaults`, so the defaults are whole when the host hands them over; the
factory parts drop `Recordings`, the factory derives nothing, and the builder takes the parts and the tools' context.
A test that records opens its store and clock itself, as the host does.

**2026-11-30, a construction rule.** Louis: "this should be a rule", with its text: required for existence through
the constructor, optional configuration as init properties with defaults. ADR 0040 is amended with it.

---
[Plans](README.md) · Related: [CL79's write-up](../learning/20-extensibility.md) · [ADR 0137](../adr/0137-a-host-composes-through-one-builder.md)
