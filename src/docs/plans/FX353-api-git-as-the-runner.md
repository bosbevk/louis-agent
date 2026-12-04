# FX353 The API's git as the runner

> **Plan.** How FX353 is built: the API's own git starts as the user the agent's children run as, with no key, and
> its reads run no program the repository names. **Elsewhere:** the hole in the [fixes table](../fixes/README.md),
> the rule in [ADR 0141](../adr/0141-one-process-owns-the-skills.md).

![FX353 at a glance: one way to start a process as an account, the engine naming the runner's account, the API's reads turning off what a repository can run, and a rule and ADR 0141 that hold it](diagrams/FX353-api-git-as-the-runner-overview.svg)

## Context

**What was found.** The boundary review's try on `ec9037b83` (F42.1, job 1 on Fable 5.2) found that the API's own
`GitRunner` (`src/hosts/LouisAgent.Api/Endpoints/Git/GitRunner.cs`) starts git with `Process.Start` directly: as the
API's user, root in the coding stack's image, with the API's whole environment, every key among it, and only
`-c core.quotepath=false`. It works in `/workspace`, the clone mounted read-write, which every child of the agent can
write as `skill-runner`. So a child can write `/workspace/.git/config` or a hook, and when a person opens the changes
page, root's git runs it with the keys.

**What was proved.** An investigator probed it in a throwaway `sdk:11.0` container with git 2.53 and the image's
`safe.directory` line: a repository owned by the runner, a configuration planted as the runner, then the API's own
arguments run as root with a key in the environment. `core.fsmonitor` on `status`, `diff.external` on `diff`, and
the `pre-commit`, `post-index-change`, `reference-transaction` hooks and `gpg.program` on a commit each ran as root
and saw the key. With `-c core.fsmonitor=false -c core.hooksPath=/dev/null -c commit.gpgSign=false --no-ext-diff`
none ran; run as the runner, the monitor still ran, but as `skill-runner` with no key. A root commit also left
root-owned files under `.git` that the runner can't write after.

**What was read, that day.** Git's own [security section](https://git-scm.com/docs/git#_security) says some
configuration and hooks "may cause Git to run arbitrary shell commands", and that the safest thing is to run git on an
untrusted repository as an unprivileged user; [githooks](https://git-scm.com/docs/githooks) lists the hooks a read or
a commit runs. So a list of keys to turn off can never be complete (`include.path` pulls in more, a later git adds
keys), and the account is what closes it. The git pack's `GitRunner.Read`
(`packs/tools/LouisAgent.Packs.Git/Running/GitRunner.cs`) already turns the programs off for a read, and runs through
`ProcessRunner` with a `ChildAccount`. No other host starts git itself: the orchestrator's `ServiceRepository` uses
`ProcessRunner.Run` with its account.

**Louis's pick, 2026-12-04, on a card:** "Amend 0141 (Recommended)": a host's own process that acts on anything the
agent can write runs as `Agent:Scripts:RunAs`, with the cleaned environment, and the API's reads also switch off what
a repository can run, the git pack's way. Chosen over flags alone (never complete, root keeps the keys) and a new ADR
of its own (which would wait on FX348).

## Design

**One start for an account.** Today `ProcessRunner.Run` builds its `ProcessStartInfo` inside: the user, the
environment cleaned by `ChildEnvironment.Clean`, the account's home. The API can't call `Run`, which is synchronous
and joins stdout and stderr, while the API keeps them apart for `-z` porcelain. So the building moves to one public
method, `ProcessRunner.CreateStartInfo`, which `Run` and the API's `GitRunner` both use. That is Fowler's
Extract Function, and it keeps the rule in one place: whatever starts a process for an account gets the same user,
environment and home.

**The engine names its children's account.** The API reaches its workspace through the engine
(`engine.WorkspaceRoot`), and the account comes the same way: `AgentEngine.ChildAccount`, from
`options.Scripts.Account`, which `AgentOptionsChecks` already proves at the start.

**The reads run nothing.** The git pack's key list and switches move to `LouisAgent.Abstractions.Tools.Git.GitReads`,
shared by the pack and the API instead of copied (the folder `Tools/` holds six files, so a subfolder). The API's
`GitRunner` gains `ReadAsync`: it lists the driver keys, blanks each, adds `core.fsmonitor=false` and
`log.showSignature=false`, and sets `GIT_OPTIONAL_LOCKS=0`; the diff-shaped reads add `--no-ext-diff --no-textconv`.
The writes (`add`, `restore`, `commit`, `merge`, `branch -d`) keep their hooks, which now run as the runner.

**A rule holds it.** An architecture test fails on a file under `src/hosts` that starts a process other than through
`ProcessRunner`, as core's rule already fails on a command line built as one string.

The interface picture, the architecture, the communication and the objects are not drawn: no container, host or call
order changes, and the one new type, `GitReads`, holds constants.

| Type | Folder | Namespace | Step |
|---|---|---|---|
| `ProcessRunner.CreateStartInfo` | `src/engine/LouisAgent.Abstractions/Tools/` | `LouisAgent.Abstractions.Tools` | 2 |
| `ProcessRunnerTests` (grows) | `src/tests/engine/LouisAgent.Core.Tests/Abstractions/` | `LouisAgent.Core.Tests.Abstractions` | 2 |
| `AgentEngine.ChildAccount` | `src/engine/LouisAgent.Core/Agent/` | `LouisAgent.Core.Agent` | 3 |
| `GitRunner.RunAsync` (as the account) | `src/hosts/LouisAgent.Api/Endpoints/Git/` | `LouisAgent.Api.Endpoints.Git` | 4 |
| `GitAccountTests` | `src/tests/hosts/LouisAgent.Api.IntegrationTests/Endpoints/Git/` | `LouisAgent.Api.IntegrationTests.Endpoints.Git` | 4 |
| `GitReads` | `src/engine/LouisAgent.Abstractions/Tools/Git/` | `LouisAgent.Abstractions.Tools.Git` | 5 |
| `GitRunner.ReadAsync` | `src/hosts/LouisAgent.Api/Endpoints/Git/` | `LouisAgent.Api.Endpoints.Git` | 5 |
| `GitReadTests` | `src/tests/hosts/LouisAgent.Api.IntegrationTests/Endpoints/Git/` | `LouisAgent.Api.IntegrationTests.Endpoints.Git` | 5 |
| `ArchitectureTests` (grows) | `src/tests/engine/LouisAgent.Core.Tests/Layout/` | `LouisAgent.Core.Tests.Layout` | 6 |

**What is reused.** `ProcessRunner`, `ChildEnvironment`, `ChildAccount` and the git pack's read, all already here; no
package.

## Steps

1. **The plan, the fix's row, and ADR 0141 amended** (docs). The rule Louis picked goes into the ADR's *Decision*.
2. **One start for an account.** Test first: a start made for an account names its user, holds no `__` setting and
   takes its caller's variables. Then `CreateStartInfo`, and `Run` built on it.
3. **The engine names its children's account.** Test first: an engine built with `Agent:Scripts:RunAs` set gives it
   back as `ChildAccount`.
4. **The API's git runs as that account, with the cleaned environment.** Test first: a `pre-commit` hook in a temp
   repository writes the environment it saw; with a `__` setting in the test's environment, `POST /v1/git/commits`
   leaves it out. Runs on any machine; the user itself is proved on Linux by the image check in *Verification*.
5. **The API's reads run nothing the repository names.** Test first: a repository whose configuration plants a file
   monitor, an external diff, a textconv and a clean filter, each writing a marker; `GET` status, a diff, a commit and
   a branch leave no marker. Then `GitReads`, the pack on it, and `ReadAsync` for every read.
6. **No host starts a process but through `ProcessRunner`.** Test first: the rule, seen failing on a file that does.
7. **Closed.** The API's design doc, the safety page's row, the fixes table, the lesson, the work log; the plan goes.

## Verification

The tests of each step, then the full suite with `main` merged. By hand, free: in the API's image, a hook planted as
`skill-runner` records `id -un` as `skill-runner` when the changes page is opened, the image's own check, if Docker
runs here; otherwise said as not checked. No paid run.

**Done when:** the API's git runs as `Agent:Scripts:RunAs` with the cleaned environment; its reads run no program the
repository's configuration names; no file under `src/hosts` starts a process but through `ProcessRunner`; ADR 0141
says so.

## Concepts

The least privilege for a process that touches what an untrusted party can write, and why a deny-list of
configuration keys can't stand in for it. Skill 15, safety and security.

## Approved during the build

---
[Plans](README.md) · Related: [the work log](../work-log.md), [ADR 0141](../adr/0141-one-process-owns-the-skills.md)
