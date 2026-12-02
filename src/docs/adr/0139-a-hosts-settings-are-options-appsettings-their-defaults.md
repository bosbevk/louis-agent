# 0139. A host's settings are options, appsettings their defaults

**Status:** Accepted · **Date:** 2026-12-01 · **Recorded:** 2026-12-02 (CL81, Louis's "Yes, write it": a host's
settings are options, appsettings their defaults) · **Amended:** 2026-12-02 (CL81's review, Louis's picks on its
cards: "Require in the API too", so every host, a web host too, starts from its own folder; and "ADR names the
exception", a setting two launch profiles of one program run differently; and "Orchestrator gets files", the usage
probe the one program without them)

![0139 at a glance: every setting a key of its section, bound and checked at start; appsettings.json names each at its default; an environment's file changes what a run needs; secrets live outside the repository](diagrams/0139-a-hosts-settings-are-options-appsettings-their-defaults.svg)

## Context

Before CL81 a host learned its settings three ways at once. Core read about a hundred by hand from the environment,
in `AgentOptions.FromEnvironment` and `LlmOptions.FromEnvironment`; each host and each pack had a `FromEnvironment`
of its own; and the rest were read with `Environment.GetEnvironmentVariable` where they were used. The values came
from `config/.env` files a loader found by walking up the folders, from compose's `environment:` blocks, and in Azure
from the apps' yamls. About a hundred limits a host might tune were constants in the code. A bad value mostly fell
back to its default without a word, and nothing listed what could be set: a person learned a setting existed by
reading the code, or a doc that had drifted from it.

.NET already has one way to do this. `Host.CreateApplicationBuilder` and `WebApplication.CreateBuilder` read
`appsettings.json`, then `appsettings.{Environment}.json`, then, in Development, the user secrets, then the
environment and the command line, each over the one before; Microsoft's options pattern binds a section of that to a
type, and checks it when the host starts. Louis, 2026-12-01: "I want to move all to appsettings", "appsettings must be
default", and "every setting possible must be in the file in order for me to know of them". This binds the framework:
core, every host library and pack, and every program on them.

## Decision

A host's settings are options, bound from configuration the .NET way, and a program's `appsettings.json` is their
list and their defaults.

- **Every setting is a key of its section.** An area's settings are one options type, a property each, at its
  default, bound from its section: `Agent:LogDirectory`, `Llm:Profiles:anthropic:Model`, `Api:Door:SessionsPerDay`,
  `Packs:Docs:Root`. The environment writes the same key with `__`, `Api__ApiKey`. Nothing reads a setting by hand
  from the environment, and an old name has no alias ([ADR 0049](0049-nothing-is-compatible-before-a-sale.md)).
- **A setting is bound once and checked at start.** `SettingsSection.Bind` binds a section, records it, and checks
  it as the host starts, so a value that can't be read, or falls outside its range, stops the host and names its key.
  A choice is an enum whose converter refuses a number or a word it hasn't
  ([ADR 0024](0024-choices-are-enums.md)); a text left blank is none. A limit a host may tune is a setting too, today's
  value its default, and a part that keeps to it is given the bound limits, never makes its own.
- **A program's `appsettings.json` names every setting it reads, at its default.** It is written from the options
  the program's composition binds, and its settings test holds it to them, so a setting added in code is in the file
  or the test fails. A secret is in it too, written empty, so the file is the whole list of what can be set. A
  program built by hand, as the orchestrator is, names its sections for the same test. The one program without the
  file is the usage probe, a framework tool that knows no program and is pointed at a provider for one run, so its
  launch profile names the profile it runs.
- **An environment's file holds only what that environment changes.** `appsettings.Development.json` for a run from
  Rider or `dotnet run`, `appsettings.Docker.json` for a container compose starts, `appsettings.Production.json` for
  Azure. A launch profile names only the environment, and a setting two profiles of one program run differently, such
  as the MCP server's transport. Compose names the environment and passes on what it takes from the shell at start,
  the model profile and the ports.
- **A secret is never in a file of the repository.** On a developer's machine it is in the user secrets, a store per
  program family; a container gets it from a git-ignored secrets file its stack's `settings.ps1` writes from that
  store; in Azure it comes from the vault, through the app's secret references, under the setting's key.
- **A host starts from its own folder.** One that finds no `appsettings.json` in its content root stops at once and
  names that folder, rather than running on defaults alone: a console host where it was started, a web host as
  `UseLouisAgent` runs its parts.

## Consequences

- A person sees every setting a program has, and its default, by opening one file; a setting that isn't there
  doesn't exist. A wrong value is found at start, by name, not later as odd behaviour.
- A new setting is a property and a regenerated golden file, with no reader to write and no list to keep by hand.
- The settings of a container and of Azure are files in the repository, reviewed like code; only the secrets live
  apart, and each place's secrets are its own.
- A clone needs its keys put in the user secrets once, and a stack's `settings.ps1` run after each change; a `.env`
  file beside a host is never read.
- A setting a tool's description states is filled from the setting, so the model is told the limit the host enforces.

## Links

- The plan: CL81, every setting in appsettings, folded into [LouisAgent.Core](../projects/LouisAgent.Core.md) and
  [Setup](../SETUP.md)
- What was learned: [Testing and shipping](../learning/18-testing-and-shipping.md)
- Microsoft: [the options pattern](https://learn.microsoft.com/dotnet/core/extensions/options),
  [configuration in .NET](https://learn.microsoft.com/dotnet/core/extensions/configuration),
  [safe storage of app secrets in development](https://learn.microsoft.com/aspnet/core/security/app-secrets),
  [secrets in Azure Container Apps](https://learn.microsoft.com/azure/container-apps/manage-secrets)

---
[Docs index](../README.md) · Related: [ADR 0024](0024-choices-are-enums.md) · [ADR 0049](0049-nothing-is-compatible-before-a-sale.md) · [ADR 0137](0137-a-host-composes-through-one-builder.md)
