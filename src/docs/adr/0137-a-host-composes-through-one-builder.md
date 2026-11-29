# 0137. A host composes through one builder

**Status:** Accepted · **Date:** 2026-11-29 · **Recorded:** 2026-11-29

![A host composes through one builder: one AddLouisAgent call on .NET's host builder, bare names for the host's parts and Add for the catalogue, a pack's settings the host's, and the catalogue from one source](diagrams/0137-a-host-composes-through-one-builder.svg)

## Context

Every program that started an agent wired it by hand: it listed its model providers in a `HostServices`, built a
catalogue, and handed both to a static `RunAsync`, and the web hosts called four `Add…` methods, two `Use…` methods in
an order only a comment held, and six `Map…` calls. Louis asked for one builder, "we have to make it easy for devs to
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
- **The host logs through core's logger**, so nothing but a protocol reaches stdout.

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

- [F140's plan](../plans/F140-one-builder.md), with Louis's picks
- [LouisAgent.Core, part 18](../projects/LouisAgent.Core.md#18-a-host-names-its-parts-with-one-builder)
- [ADR 0120](0120-nothing-is-hand-wired-from-the-framework.md), [ADR 0009](0009-message-text-as-enum-templates.md)
- [Microsoft, .NET generic host](https://learn.microsoft.com/en-us/dotnet/core/extensions/generic-host)
