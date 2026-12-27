# LouisAgent.Orchestrator — design

> **Kind:** program (a console app) · **Path:** `demos/louis-agent/hosts/LouisAgent.Orchestrator/` · **References:** LouisAgent.Core · **Talks to:**
> LouisAgent.Api over HTTP + SSE · **Docker:** `Dockerfile.orchestrator` (no compose file of its own) ·
> **Status:** proof of concept
> **Also shows:** `component`, `activity`

![The orchestrator: it watches a log, reads its runbook, and has louis-agent fix it](diagrams/LouisAgent.Orchestrator.svg)

## Purpose

A second agent, built on the same core, that watches one microservice's error log, decides what each exception needs
from a **runbook per API method**, has louis-agent fix the ones the runbook allows, and then checks louis-agent's work
itself before calling anything fixed. It never edits code.

## How it works

![The orchestrator: one error, from the feed to a decision](diagrams/LouisAgent.Orchestrator-how-it-works.svg)

### 1. Poll

It starts in `Program.cs` by reading new events from the service's error log. The triage pack's `JsonLinesErrorFeed`
remembers the ids it has handled in `processed.txt`, so each event is triaged once, and a failed triage stays
unhandled for the next run. `--once` runs a single pass.

*Decided in:* F106.3.1.

### 2. Triage

Each event is triaged with a fresh history. The runbooks are the system prompt, the event is fenced off as untrusted
data, and the model's only tools are `ServiceTools` and `FixChecks`, handed to the engine through `AgentEngine`'s
`toolsets:`.

### 3. Fix

When the decision is to fix, `CallLouisAgentFix` checks `main` out (stashing anything left over), opens a session on
LouisAgent.Api and sends the fix request. It streams the reply, sends "continue" up to three times if the reply ends
without a `FIX-RESULT`, and then deletes the session.

### 4. Verify

A claim is not proof, so the orchestrator checks for itself. The commit must exist on the fix branch, which starts
from `main` and isn't on `main`. The request that failed must now return 200. And the whole test suite must pass.

### 5. Record

It writes the `DECISION` line, the records in `fixes.jsonl`, `escalations.jsonl` and `acknowledged.jsonl`, and every
message both ways in the Markdown `agent-comms.md`.

### 6. Cost

louis-agent's usage comes with each reply (from `message_delta`), and the triage's from its own `UsageScope`. The comms
log shows both for each error, and a run total split by agent, and `fixes.jsonl` and `decisions.jsonl` carry them. A
request that times out fails that error, not the run: only Ctrl+C ends a run early. Costs are shown in the display
currency, with rates from demo-api's `/v1/rates` and one rate for both agents, and the rate and the USD charged sit
under the run total. The jsonl files keep USD.

*Decided in:* F3, FX7, F14.

The pieces:

![The orchestrator: the poll, its engine and tools, and what it writes down](diagrams/LouisAgent.Orchestrator-diagrams.svg)

![One error fixed: louis-agent claims the fix, and the orchestrator's own checks decide whether to trust it](diagrams/LouisAgent.Orchestrator-sequence.svg)

![The types: three decisions for the model, a client for the API, code that checks the fix, and the logs it writes](diagrams/LouisAgent.Orchestrator-interface.svg)

## Structure

| Path | What's in it |
|---|---|
| `Program.cs` | Start-up, the poll loop, the triage prompt, `Decision` parsing, runbook loading (`OrchestratorSkills`) |
| `Tools/ServiceTools.cs` | The fix and the two decisions: `CallLouisAgentFix`, `EscalateToHuman`, `AcknowledgeError`; the fix prompt; returning to `main` |
| `Tools/Checks/FixChecks.cs` | The checks of a fix the coding agent claims (F106.3.1, split out by responsibility): `VerifyFixCommit`, `ReplayRequest`, `RunServiceTests` |
| `Client/LouisAgentClient.cs` | Sessions on LouisAgent.Api, SSE parsing into `AgentReply` (text, tool calls with inputs and results), `FIX-RESULT` parsing |
| the triage pack's `Feed/JsonLinesErrorFeed` | Reads the error log, skips handled and malformed events, accepts only plain-token ids, in the triage pack so every department's workflow reads the same feed |
| `Comms/CommsLog.cs` | The Markdown conversation log: per error, messages, replies, checks, summary; a run summary table |
| `OrchestratorSettings.cs`, `OrchestratorOptions.cs` | The `Orchestrator` section as bound, and the options it is turned into, paths made whole |
| `appsettings.json`, `appsettings.Development.json` | Every setting it reads at its default, written from what it binds and held by `OrchestratorAppSettingsTests`; what a local run changes |
| `Messages/` | `OrchestratorToolMessage` (what its tools return and send louis-agent), `OrchestratorLogMessage` (its log lines: stderr, tagged `[orchestrator]`, and the run file with `Agent:LogDirectory`), `OrchestratorErrorMessage`; in `Holes/` the records that fill the log lines, by what the orchestrator is doing (starting up, the comms log, an error event, a fix, the checks; ADR 0119) |
| `demos/louis-agent/identity/LouisAgent.Identities.Coding/agents/louis-agent/voice-orchestrator.md` | The workflow every error goes through: its mode, one of the coding identity's prompts |
| `Skills/<service>/` | `service.md` (owners, policies) and one runbook per API method — see [Runbooks](orchestrator-runbooks.md) |

## Configuration

Where it runs: as its own program beside the service it watches, in its own container or on the PC.

In its container, `Dockerfile.orchestrator`'s image, the service is mounted at `/service` and the orchestrator's state
at `/state`. The image sets `DOTNET_ENVIRONMENT` to `Docker` itself, since no compose file starts it, so its
`appsettings.Docker.json` names those two folders, its log folder inside the state, and the user its children run as.
Every `git` and every `dotnet run`
or `dotnet test` it starts runs as `skill-runner`, the same user the stack's images make, with the same build arguments
for its ids. Git trusts only `/service` for that user.

`/state` stays root's. The orchestrator writes its records there as root, and a user who can write a folder can swap any
file in it for a link that root would then write through. So at start, when it has a runner account, it asks that
account `test -w /state` and refuses to start on any answer but "can't write", naming the folder and how to repair it.
A state folder that is itself a link, one that leads nowhere too, is refused before it is made or read, since root
would write through it to wherever it leads, and the message says to point the setting at a real folder. It walks the
folder too, one folder at a time, never going into a link, so a link back up can't send it round in a loop,
and refuses to start while any entry in it is a link, naming each, since one left from a time the runner could write
there would lead root's write anywhere. Any reparse point counts as a link, one .NET can't name a target for too, such
as a link made inside a Linux container seen from Windows. A folder in it the walk can't read stops the start as well,
since a link could lie inside unseen. The comms log's folder, the log folder and the audit record's folder inside it,
`audit/`, which root writes as well, go through both checks, all of them before the run log opens, since that writes
in the log folder at once. In its container the
log folder is `/state/logs`, so its run log, its usage ledger and its audit record of every tool call sit in the
guarded volume and are kept across runs. Nobody calls the orchestrator, so its record names no one, and every line
says *unattributed*; each triage turn's cause is the id of the error event it works on, so a line leads back to that
error, never to a session. The
request a check replays still runs as the runner and logs its errors somewhere of its own: `/replay`, the folder the
image gives the runner (`ReplayErrorsDirectory`). No volume lies over it and nothing reads it back, so it starts empty
each run. On a Linux host the mounted service must be the runner's to write, which `RUNNER_UID` and `RUNNER_GID` set to
your own ids give.

![Where the orchestrator runs: beside the watched service, polling its error log, asking louis-agent's API for a fix and writing its records](diagrams/LouisAgent.Orchestrator-deployment.svg)

Its settings are its `Orchestrator` section: `ServiceRoot` (required), `Service`, `ServiceProject`, `LouisAgentUrl`,
`LouisAgentApiKey` (a secret, from the `louis-agent` user secrets; none sends none), `StateDirectory`,
`ReplayErrorsDirectory` (required, a folder apart from the state one; `appsettings.Development.json` names one under
`data/orchestrator`), `CommsLog` and
`PollInterval` (15 seconds by default, a second to a day, checked at start as core's limits are); the model from the
usual `Llm` profile. Its `appsettings.json` names every one
of them at its default, with core's `Agent`, `Llm` and `Limits` sections, and is copied beside the program, which
reads it from there. `appsettings.Development.json` holds what a local run changes, its log, prices and rates paths
and its state's folders, and its launch profile only runs it as Development. No compose file starts it, and a run sets
`Orchestrator__ServiceRoot` by hand.

## Extending it

The steps are in [Change the orchestrator](../guides/change-the-orchestrator.md). In short: a behaviour change is a
runbook where it can be; a tool is a public method on `ServiceTools` or `FixChecks`, and it says with `[ToolEffect]`
what it does to the world, since the engine refuses a tool that doesn't. The six declare it from their code.
`VerifyFixCommit` only reads git, and it is read-only because each read first lists the programs the repository's
configuration names, its filters and diff drivers, and passes each one empty, turns off the file monitor and the
optional lock that would fire the index's hook, and leaves submodules' own files unread, with the framework's
`GitReads` and `GitSettings`, as the git pack and the API do. That matters here more than anywhere: the coding agent
whose commit is checked can write that configuration with its build, and a file monitor it planted could hide a change
from the clean tree's check. When those programs can't be listed, the read doesn't run, and the check fails saying so.
The same goes while a setting has git read a secret file, and then the run back to main stops too. The two other checks
run the service's own code, the replay and the test run, so they count as destructive and open-world, as any tool that
runs code the workspace chooses does.
Both stop when the run does, so Ctrl+C doesn't wait for a test run to end. When a check leaves a program that may still
be running, its answer and the comms log say so, in place of the line it would have picked. The fix, which has
the coding agent change and commit the code over the network, is destructive and open-world too. The escalation and
the acknowledgement only add a line to the run's own files.

## Tests

`demos/louis-agent/tests/LouisAgent.Orchestrator.Tests` — see [tests](../../../../src/docs/projects/tests.md): the feed, the SSE client and `FIX-RESULT`, decisions,
runbook loading, the comms log, and the git checks against a throwaway repository. No test runs the whole loop against a real
model.

## Limits and plans

POC choices: a JSON-lines error log instead of an error tracker, a local branch instead of a pull request, polling
only → [orchestrator design](../specs/ORCHESTRATOR_DESIGN.md). Estimates, budgets,
stopping at account limits, results as tool calls → [F6](../../../../src/docs/features/F06-estimates.md),
[core's busy moments and account limits](../../../../src/docs/projects/LouisAgent.Core.md#17-a-busy-moment-and-an-account-at-its-limit); the site's budgets are
[LouisAgent.Api.Budgets](../../../../src/docs/projects/LouisAgent.Api.Budgets.md), and the orchestrator deferring a
fix it can't afford is F39.

## Related docs

[Runbooks](orchestrator-runbooks.md) ·
[Agent to agent](../../../../src/docs/AGENT_COMMUNICATION.md#agent-to-agent-the-orchestrator-and-louis-agent) ·
[Orchestrator design](../specs/ORCHESTRATOR_DESIGN.md)

---
[Projects](../../../../src/docs/projects/README.md) · Previous: [LouisAgent.Mcp](../../../../src/docs/projects/LouisAgent.Mcp.md) · Next: [LouisAgent.UsageProbe](../../../../src/docs/projects/LouisAgent.UsageProbe.md)
