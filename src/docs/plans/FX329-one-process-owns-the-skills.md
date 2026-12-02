# FX329 One process owns the skills folder

A plan for a fix, approved to be built unattended. Today every host that runs the agent (the API, the MCP server,
the ACP server in Rider, the local agent) reads and writes the same skills folder on its own. FX328 gave each host
one library and one lock, but a lock in one process means nothing to another. So a draft the MCP server publishes
can replace the one a person is approving through the API, between the API's check of the hash and its move, and
a skill being run in one process can be changed under it by another. This fix makes one process, the API, the only
owner of the folder. Every other host asks it, and runs a skill only from an immutable snapshot of the version it
was given.

![FX329 at a glance: the API owns the skills, one seam, snapshots, failing closed, a volume, scripts as another user](diagrams/FX329-one-process-owns-the-skills-overview.svg)

## Context

The outside review of #668 found it: the library's lock guards a draft's check and act inside one process only.
Louis, 2026-12-02, made it a requirement for this pull request: "One process owns the folder… The API-hosted skills
library is its authoritative owner. MCP, ACP and local-agent must not independently mutate or make
version-sensitive decisions… Centralise draft publication, reading and hashing, approval, keep, rejection and the
creation of immutable execution snapshots through the authoritative owner. Other hosts may execute a snapshot
locally, but must never execute from a mutable shared draft folder. Do not introduce a filesystem lock… Add
integration tests using separate processes: old hash can't approve a replacement; a replacement can't change the
version being read or executed; concurrent publish+approve keep the invariant; an unavailable authority fails
safely. A correctness requirement, not a deployment limitation."

His picks on the cards, the same day: the rule is a new ADR 0141, in this pull request. The folder can't stay
reachable by the API's own tools, so it moves to a named Docker volume only the API's container mounts, seeded
once from the repo's skills, with a seed upgrade an explicit, versioned step. ADR 0141 also holds that every child
process an agent starts runs as a user with no write rights on the skills (`Agent:Scripts:RunAs`; a `RunAs` that
names no user stops the start; empty on Windows and in development). And a child's environment loses the API's
keys and secrets (`Api__*` and the rest), in this fix. The design under those picks was investigated
(investigate-a-finding): one async seam in core, the owner and a proxy behind it, the owner proving a draft, the
proxy failing closed, an ETag poll for changes, and a test host process for the cross-process tests.

### What was looked up

`SkillLibrary` (core, `Prompting/Headers/Agent/Library/`) is the one class every skill path goes through: the
door's `Use`, `HashOf`, `ReadDraft`, `Drafts`, `IsDraft`, `Approve`, `Keep`, `Reject`, `Publish` and `Reload`, and
its `Approved` list and `Changed` event. Its callers are `SkillDoor`, `SkillDrafting` (which proves a draft by
running its script in a staging folder inside the skills folder, then publishes), `SkillDecisions`,
`UserCommands`, `EngineSkills` and `AgentEngine`'s `DraftHash` and `WaitingDraft`. A host finds its folder with
`SkillFolder.Find` and builds its library in `ProfileEngineBuilder`. In the demo's compose file, all four
containers bind-mount `demos/louis-agent/skills` at `/skills`, and the repo at `/workspace`.

Two outside behaviours the plan rests on, read on the day. Docker copies an image's content into an empty named
volume on its first mount, and Compose creates a named volume on the first `up` and keeps it after
([Docker: volumes](https://docs.docker.com/engine/storage/volumes/)); the plan seeds in the app instead, so the
seed's version is ours to say. .NET's `ProcessStartInfo.UserName` on Unix looks the user up by name with
`getpwnam_r` and hands its ids and groups to the native fork
([source](https://source.dot.net/System.Diagnostics.Process/System/Diagnostics/ProcessUtils.Unix.cs.html)); that the
child really runs as that user, and what a parent that isn't root gets, was not confirmed in the source, so step 1
proves it on Linux first, and the plan stops there if it doesn't hold.

## Design

The engine's skill parts stop holding `SkillLibrary` and hold `ISkillLibrary`, an async seam. On the API it is the
owner, `SkillLibrary`, over the volume. On every other host whose settings name an authority, it is
`RemoteSkillLibrary`, a proxy that calls the API's `/v1/skills` routes with the host's key. The owner does every
version-sensitive thing in its one process, under its one lock: it proves a draft and publishes it, hashes and
reads it, decides on it by hash, and cuts a snapshot. A snapshot is the files of one version, named by its hash,
copied out under the lock; the door runs a skill only from a snapshot, an approved one too, so nothing that lands
mid-run changes what runs. The proxy holds no state but the last approved list and its ETag, which it polls and
which raises `Changed` when it moves. When the owner can't be reached, the proxy refuses: no draft, decision or run,
and the model is told the skills' owner is unreachable. Nothing falls back to a local folder.

![FX329 interface design: ISkillLibrary, the owner, the proxy, the snapshot and the routes](diagrams/FX329-one-process-owns-the-skills-interface-design.svg)

![FX329 architecture: the API alone mounts the skills volume, the others ask it, scripts run as another user](diagrams/FX329-one-process-owns-the-skills-architecture.svg)

![FX329 communication: a draft from Rider, approved by its hash, then run from a snapshot](diagrams/FX329-one-process-owns-the-skills-communication.svg)

The objects picture is left out: each host still holds one library for all its engines, as FX328 made it, and
only which class that is changes.

### Namespace map

| Type | Folder | Namespace | Step |
|---|---|---|---|
| `ProcessRunner` (runs as a user, a clean environment), `ScriptInterpreters.RunAs` | `src/engine/LouisAgent.Abstractions/Tools/`, `src/engine/LouisAgent.Core/Config/` | as now | 1 |
| `ISkillLibrary`; `SkillLibrary` behind it; its callers | `src/engine/LouisAgent.Core/Prompting/Headers/Agent/Library/` and the callers' folders | as now | 2 |
| `SkillSnapshot`, the door running one | `Library/`, `Door/` | as now | 3 |
| The wire records of the skills routes | `src/engine/LouisAgent.SessionStream/Wire/Replies/Skills/` | as now | 4 |
| `SkillHandlers`, `SkillEndpoints` | `src/hosts/LouisAgent.Api/Endpoints/Skills/` | `LouisAgent.Api.Endpoints.Skills` | 4 |
| `RemoteSkillLibrary`, `Agent:SkillAuthority`, `Agent:SkillAuthorityApiKey` | `Library/Remote/`, `src/engine/LouisAgent.Core/Config/` | `…Agent.Library.Remote` | 5 |
| `ProfileEngineBuilder` picking the library, the programs' settings | `src/engine/LouisAgent.Core/Hosting/Engines/`, the demo's programs | as now | 6 |
| `SkillSeed`, `Agent:SkillsSeedDirectory` | `Library/Seeding/` | `…Agent.Library.Seeding` | 7 |
| The compose volume, the API image's run-as user | `demos/louis-agent/docker/` | | 8 |
| `LouisAgent.Skills.TestHost`, the cross-process tests | `src/tests/engine/` | | 9 |
| The tests of each step | beside each, in the mirrored test folders | | 1-9 |

### What is reused

The library and its lock, as FX328 left them; `SkillDraftHash` for every decision and snapshot; the API's key gate
for the routes; `StubHandler` for the proxy's tests; .NET's `ProcessStartInfo.UserName` and its `Environment`
for the child. No package.

## Steps

1. **A child runs as `Agent:Scripts:RunAs`, with a clean environment.** `ProcessRunner` sets the user when one is
   named and removes `Api__*`, the model keys and the other secrets from the child's environment. A `RunAs` that
   names no user on the machine stops the start, naming the key. Tests: the environment a child sees (unit), and
   on Linux a child's `id -u` (integration, skipped elsewhere, and on CI it runs).
2. **`ISkillLibrary`, and every caller on it.** The seam is async; `SkillLibrary` implements it, and drafting moves
   behind it (`DraftAsync` proves and publishes in the owner). Behaviour doesn't change: the library's, the door's,
   the drafting's and the decisions' tests hold it, moved onto the seam.
3. **A skill runs from a snapshot.** The owner cuts the files of the version a hash names, under the lock; the door
   runs only a snapshot, an approved skill too. Test first: a draft replaced while its run reads it still runs the
   kept version.
4. **The skills routes.** `/v1/skills` on the API, behind the key: the approved list with an ETag, drafting, a
   draft's reading with its hash, a decision by hash, and a snapshot. Tests through `ApiTestHost`, a stale hash
   refused and a stranger without the key refused.
5. **`RemoteSkillLibrary`.** The proxy over those routes, with `Agent:SkillAuthority` and its key; the ETag poll
   raises `Changed`; an unreachable owner refuses with its own message. Tests with `StubHandler`.
6. **A host picks its library.** `ProfileEngineBuilder` builds the proxy when the authority is set, the owner
   otherwise; the MCP, ACP and local agent programs name the API as their authority in Docker. Tests: the builder's
   choice, and the programs' settings tests.
7. **The seed.** `SkillSeed` copies `Agent:SkillsSeedDirectory` into an empty skills folder once and writes its
   version to `.seed`; a newer seed is applied only by its explicit command, never on start. Tests: seeded once,
   never over a person's approvals, upgraded on the command.
8. **The compose stack.** A named volume mounted by the API alone, owned by the API's user and closed to others; the
   API image gets the run-as user (uid 10001); the other three lose their `/skills` mount and name the API. Checked
   by `docker compose config` and the deploy files' tests.
9. **The cross-process proof.** `LouisAgent.Skills.TestHost`, a small program that is a host on a skills folder,
   and four integration tests over separate processes: an old hash can't approve a replacement; a replacement
   can't change the version being read or run; publishing and approving at once keep the invariant; an
   unreachable owner fails closed.
10. **ADR 0141, the docs and the fold.** ADR 0141 (one process owns the skills, the run-as rule, the clean
    environment); core's and the API's design docs, the demo's docker guide and SETUP; the fixes row, the lesson,
    the work log; the plan deleted.

## Verification

Each step's tests, seen failing first. Core's rule tests after every step that adds a file. Step 1's Linux test and
step 9's four run in CI, on Ubuntu. By hand: the compose stack up, a draft made through Rider's agent and approved
in the web app, and the volume's owner and mode looked at in the container. No paid run.

**Done when:** no host but the API opens the skills folder in Docker; every decision and every run names a version
by its hash and gets that version; an unreachable owner refuses; a script can't write the skills or read a key;
the four cross-process tests pass in CI; ADR 0141 is written.

## Concepts

Step 2 is *Proxy* and *Remote Facade* (Gang of Four; Fowler): one interface, the real thing in one process, a
stand-in everywhere else. Step 3 is *immutable snapshots*: what runs is a copy that can't change. Step 5 is *fail
closed*: no answer is safer than a stale one. Step 1 is *least privilege*. Skill 15 in [GOAL.md](../GOAL.md),
safety and security, and skill 11, protocols: a host asks another over HTTP for what it alone owns.

## Approved during the build

**2026-12-02, Louis:** FX329 in this pull request; a new ADR 0141; the volume owned by the API, seeded once with
versioned upgrades; the run-as rule in ADR 0141; a child's environment stripped of keys and secrets; built
unattended, with every finding sent to investigate-a-finding.

---
[Docs index](../README.md) · [Plans](README.md) · Related: [ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md)
