# 0137. A host composes through one builder

**Status:** Accepted · **Date:** 2026-11-29 · **Recorded:** 2026-11-29 · **Amended:** 2026-11-30 (F140.3, Louis's pick
"Amend ADR 0137": an agent ships as one package); 2026-11-30 (CL79, Louis: "yes to the ADR line": an engine is made
only through its builder)

![A host composes through one builder: one AddLouisAgent call on .NET's host builder, bare names for the host's parts and Add for the catalogue, a pack's settings the host's, and the catalogue from one source](diagrams/0137-a-host-composes-through-one-builder.svg)

## Context

Every program that started an agent wired it by hand: it listed its model providers in a `HostServices`, built a
catalogue, and handed both to a static `RunAsync`, and a web host, the coding agent's API among them, called several
`Add…` methods, its `Use…` methods in an order only a comment held, and a `Map…` call for each part. Louis asked for one builder, "we have to make it easy for devs to
work with, to add an agent and to configure a host", and F140 builds it, a child at a time. F140.1 built the builder
and moved every console host onto it. What it settled binds every host after it, F140.2's web hosts and F140.3's agent
packages among them, so it is written down once here. [ADR 0120](0120-nothing-is-hand-wired-from-the-framework.md) holds
the same idea on the sites' side.

## Decision

A host's program composes its agent through one call, `builder.AddLouisAgent(agent => …)`, on .NET's
`IHostApplicationBuilder`, the same for a console host and a web host, and runs the host it made. It binds the
framework: every host library and every program on it.

- **The names.** A part of the host has a bare name, as `Anthropic()`, `Web()`, `Telemetry()` and `RiderTools()` do,
  and each is an extension method in its own project. What goes into the catalogue takes `Add`, as `AddCatalog`,
  `AddPack`, `AddIdentity` and an agent's own `Add…()` do. `BuilderNamesTests` holds every method and extension on the
  builder to it.
- **A library adds its part through the builder's `Services`**, the host's own container, as ASP.NET's
  `AuthenticationBuilder` carries its own. Core owns the container and the host's lifecycle and never names a library;
  each library's part is an extension method that registers its services there while `AddLouisAgent` runs, and never
  changes them after the host is built.
- **A web host's parts run in stages.** Each names its stage, `HostStage`: who you are, the key, files, pages, routes.
  `UseLouisAgent()` runs them in that fixed order, and within a stage in the order they were named, so no program
  orders its middleware itself and the accounts always come before the key. `HostPart` and `HostStage` sit in the API
  layer, not in core, since a stage runs on a `WebApplication`. A site's own pages and routes are `Pages(…)` and
  `Routes(…)` parts, run at their stages, and a routes part is handed the API's own `/v1` group, so the API's key rule
  and its errors hold for it.
- **A pack's settings are the host's.** A host adds a pack that takes settings as an instance it builds with them. An
  agent only asks for a pack by its type and passes no settings. `AddPack<T>()` has no `new()` constraint: a type is
  the host's instance of it, else one built from its parameterless constructor, else start-up stops and names it. The
  same type asked for twice is one pack, and two instances of one type stop start-up.
- **An agent ships as one package.** Its project, `LouisAgent.Agents.{Agent}`, holds one extension method on the
  builder, in the package's own namespace, named `Add` and the agent (`AddGuide()`): it asks for each pack the
  identity names by its type and adds the identity. The identity's project stays on the contracts alone, and the packs
  stay packages of their own the agent's package depends on. A host adds the agent with that one line and writes no
  catalogue for it; an agent's eval file travels with its identity, and a recorded run stays with the host.
- **An engine is made only through its builder.** `AgentEngine.CreateBuilder(skills, model, options, limits)`, a
  `With…` call for each part that differs from its default, then `Build()`, is the one way to make an engine, for a host's engine
  factory and for another agent built on core alike. Every part beside the three every agent needs is a property of
  one record, `AgentEngineParts`, with its default; the engine's constructor is internal and takes that record, so a
  new part is one property and one builder call, never another parameter. `AnEngine_IsMadeOnlyThroughItsBuilder`
  holds it.
- **The catalogue comes from one source**: a whole one with `AddCatalog`, or one built with the `Add…` calls, never both.
- **The `.env` files load first**, inside `AddLouisAgent` and before the program's lambda runs, and the host's
  configuration is reloaded in place, so a pack built with its settings in the lambda reads them.
- **`AddLouisAgent` owns the host's logging.** It removes every provider added before it and puts core's own in their
  place, which writes to stderr, so nothing but a protocol reaches stdout. A provider added after the call stays.
- **A console host owns the host it was given**: it starts it, runs, then stops and disposes it, even when the run
  fails. Asked to stop, it cancels the run and waits for it, at most a named grace period, before it stops and
  disposes the host, so a run never outlives the services it uses unseen; a run still going after the grace is left
  behind, and the log says so. The MCP server runs on the program's one host too: its SDK registers on the
  builder's own services, and the builder is the one its transport needs.

`AgentHost.Build`, `AgentCatalog` and `HostServices` stay public, for a host that wants its parts by hand.

## Consequences

- A program is a few lines, and a part a library adds is one method a host calls, with no change to core.
- A name can't drift from what the method does: a bare method that adds to the catalogue, or an `Add…` one that
  doesn't, fails the build's tests.
- A host adds an agent with one line and knows only which of its packs take settings, since it adds those itself. An agent that needs its own
  setup of a pack another agent shares can't have one; that case is planned when a real agent brings it.
- Core references `Microsoft.Extensions.Hosting.Abstractions`, and the CLI's and ACP's libraries
  `Microsoft.Extensions.Hosting`.
- A web program is one `AddLouisAgent` and one `UseLouisAgent`; a part a library adds runs in the stage it names,
  with no change to core.
- Every engine reads the same way where it is made, and a part added to the engine reaches every caller through one
  builder call. A published package from before the builder still has its public constructor, so a workflow that
  proves an old release keeps calling it until a release brings the builder.

## Links

- [LouisAgent.Core, part 18](../projects/LouisAgent.Core.md#18-a-host-names-its-parts-with-one-builder), how the
  builder works, and [part 14](../projects/LouisAgent.Core.md#14-the-engine-from-the-inside), how an engine is made
- [F140's plan](https://github.com/bosbevk/louis-agent/blob/c44925627/src/docs/plans/F140-one-builder.md), with Louis's picks, as it stood when F140 closed
- [ADR 0120](0120-nothing-is-hand-wired-from-the-framework.md), [ADR 0009](0009-message-text-as-enum-templates.md)
- [Microsoft, .NET generic host](https://learn.microsoft.com/en-us/dotnet/core/extensions/generic-host)
