# 0137. A host composes through one builder

**Status:** Accepted · **Date:** 2026-11-29 · **Recorded:** 2026-11-29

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
- **A pack's settings are the host's.** A host adds a pack that takes settings as an instance it builds with them. An
  agent only asks for a pack by its type and passes no settings. `AddPack<T>()` has no `new()` constraint: a type is
  the host's instance of it, else one built from its parameterless constructor, else start-up stops and names it. The
  same type asked for twice is one pack, and two instances of one type stop start-up.
- **The catalogue comes from one source**: a whole one with `AddCatalog`, or one built with the `Add…` calls, never both.
- **The `.env` files load first**, inside `AddLouisAgent` and before the program's lambda runs, and the host's
  configuration is reloaded in place, so a pack built with its settings in the lambda reads them.
- **`AddLouisAgent` owns the host's logging.** It removes every provider added before it and puts core's own in their
  place, which writes to stderr, so nothing but a protocol reaches stdout. A provider added after the call stays.
- **A console host owns the host it was given**: it starts it, runs, then stops and disposes it, even when the run
  fails. Asked to stop, it cancels the run and waits for it, at most a named grace period, before it stops and
  disposes the host, so a run never outlives the services it uses unseen; a run still going after the grace is left
  behind, and the log says so. The MCP server is the one exception for now. Its transport runs on a second host of
  the MCP SDK's own, which logs to stderr by its own setting, and the program's host is only where the parts were
  composed, disposed when the server finishes. F140.2's register phase moves the SDK onto the program's own builder,
  and the exception ends then.

`AgentHost.Build`, `AgentCatalog` and `HostServices` stay public, for a host that wants its parts by hand.

## Consequences

- A program is a few lines, and a part a library adds is one method a host calls, with no change to core.
- A name can't drift from what the method does: a bare method that adds to the catalogue, or an `Add…` one that
  doesn't, fails the build's tests.
- A host must know which of its agents' packs take settings, since it adds those itself. An agent that needs its own
  setup of a pack another agent shares can't have one; that case is planned when a real agent brings it.
- Core references `Microsoft.Extensions.Hosting.Abstractions`, and the CLI's and ACP's libraries
  `Microsoft.Extensions.Hosting`.
- A web host's parts that must run in an order name their stage, which F140.2 builds under this decision.

## Links

- [LouisAgent.Core, part 18](../projects/LouisAgent.Core.md#18-a-host-names-its-parts-with-one-builder), how the
  builder works
- [F140's plan](../plans/F140-one-builder.md), with Louis's picks, while F140 is open
- [ADR 0120](0120-nothing-is-hand-wired-from-the-framework.md), [ADR 0009](0009-message-text-as-enum-templates.md)
- [Microsoft, .NET generic host](https://learn.microsoft.com/en-us/dotnet/core/extensions/generic-host)
