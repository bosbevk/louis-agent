# Change the orchestrator

> **How-to.** Change `demos/louis-agent/hosts/LouisAgent.Orchestrator`, the agent that watches a service's errors and has louis-agent fix
> them: a runbook, a tool, a setting, its tests, and a run. **Elsewhere:** how it works in
> [LouisAgent.Orchestrator](../projects/LouisAgent.Orchestrator.md); how it decides and how to write a runbook in
> [Runbooks](../projects/orchestrator-runbooks.md).

![Change the orchestrator: a runbook first, then a tool, a setting, its tests and a run](../diagrams/change-the-orchestrator.svg)

The orchestrator is a second agent on core with its own model. It reads new error events from a service's log, triages
each one with the service's runbooks as its system prompt and `ServiceTools` as its only tools, asks louis-agent's API
for a fix when one is allowed, and checks the claim itself. It is a proof of concept: in Phase 6 it becomes the
`voorman` identity on core ([ADR 0031](../../../../src/docs/adr/0031-orchestration-is-an-engine-function.md)), so keep changes small.

## Change what it decides: a runbook

Most changes are a runbook, not code: a method's expected behaviour, whether it may be fixed, what to check. Follow
[Adding and changing runbooks](../projects/orchestrator-runbooks.md#adding-and-changing-runbooks): a file
`Skills/<service>/<method>.md` from the template, named exactly as the error events name the method. Runbooks are copied
into the build, so rebuild after a change.

## Add a tool

1. Write its test first in `demos/louis-agent/tests/LouisAgent.Orchestrator.Tests`.
2. Add a public method to `Tools/ServiceTools.cs` with a `[Description]` on it and on each parameter. Every public
   method there is a tool the model can call, so a helper stays `private` or `internal`.
3. It returns text; a failure is text with its reason, from `Messages/OrchestratorToolMessage`
   ([ADR 0009](../../../../src/docs/adr/0009-message-text-as-enum-templates.md)).
4. Anything it runs (git, the service's tests) takes its arguments as a list, never a shell line
   ([ADR 0004](../../../../src/docs/adr/0004-arguments-as-data.md)). A claim from louis-agent is checked, never trusted.
5. Tell the model when to use it: the runbooks' `service.md` or the method runbooks.

`ServiceTools.cs` is at the 200-line limit: a new group of tools goes in a class of its own, passed to the engine
beside it, as the checks of a fix are in `Tools/Checks/FixChecks.cs` (`.WithToolsets([tools, checks])` in `Program.cs`).

## Add a setting

Settings are read once in `OrchestratorOptions` (`FromEnvironment`), named `ORCHESTRATOR_*`; a new one gets a property
there with its default, a test, and a line in the design doc's *Configuration*.

## Test and run it

```bash
dotnet test demos/louis-agent/tests/LouisAgent.Orchestrator.Tests
dotnet run --project demos/louis-agent/hosts/LouisAgent.Orchestrator -- --once     # one pass over the service's new errors
```

The tests cover the feed, the SSE client and `FIX-RESULT`, the decisions, loading the runbooks, the comms log, and the
git checks against a throwaway repository. A run needs a service (`Orchestrator:ServiceRoot`) and a louis-agent API
(`Orchestrator:LouisAgentUrl`, `Orchestrator:LouisAgentApiKey`), and spends real money on both agents' models, so ask first.
`agent-comms.md` then shows what it decided and what it sent.

To run it in its container instead, build the image from the repo's root, then mount the service and a volume for its
state. On a Linux host add `--build-arg RUNNER_UID=$(id -u) --build-arg RUNNER_GID=$(id -g)` to the build, so the
runner can write the service; that holds for Docker run as root, not for rootless Docker or user-namespace
remapping, which map the ids onto others. Pass the API's address and key as `Orchestrator__LouisAgentUrl` and
`Orchestrator__LouisAgentApiKey`, and the model's key as `Llm__Profiles__anthropic__ApiKey`.

```bash
docker build -f demos/louis-agent/docker/images/Dockerfile.orchestrator -t louis-agent-orchestrator .
docker run --rm -v <the service>:/service -v orchestrator-state:/state louis-agent-orchestrator --once
```

The state volume is root's, and the orchestrator won't start if its runner could write it, if the folder is itself a
link, or while a link lies in it. Its log folder, `/state/logs`, lives inside it, so the run log, the usage ledger and
the audit record of every tool call are kept across runs and guarded the same way, the audit record's own folder too,
checked before the run log opens. A folder that is a link is repaired by pointing the setting at a real folder, never
by the command below, which would delete the link and leave the records where it led. A volume made by an older image may be the runner's, and may hold a link the runner left. To repair it without
losing its records, take the links out and give it back to root from a throwaway container. It deletes only links
and leaves every record as it is; if a deleted link stood where the audit record expects a writer's lock file, the
next start refuses until a person has looked, since recovery can't tell whether that writer lives:

```bash
docker run --rm -v orchestrator-state:/state mcr.microsoft.com/dotnet/sdk:11.0 sh -c "find /state -type l -print -delete && chown -R root: /state && chmod -R go-w /state"
```

## Before you ask for a review

- [ ] A behaviour change is a runbook where it can be.
- [ ] A new tool returns text, takes its arguments as data, and has its test.
- [ ] Every text is an orchestrator message enum member.

---
[Guides](../../../../src/docs/guides/README.md) · [Docs index](../../../../src/docs/README.md)
