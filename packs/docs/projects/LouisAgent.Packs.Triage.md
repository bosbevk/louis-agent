# LouisAgent.Packs.Triage

> **Explanation.** What the triage pack does and why it's built this way. **Elsewhere:** the workflow it serves in
> [the F106.3 plan](../../../src/docs/plans/F106.3-triage-and-fix-a-service.md); building a pack in
> [Build a pack](../../../src/docs/guides/build-a-pack.md); the service it reads, the louis-agent demo's
> [samples](../../../demos/louis-agent/samples/README.md); the orchestrator that read the feed before, in
> [its doc](../../../demos/louis-agent/docs/projects/LouisAgent.Orchestrator.md).
> **Kind:** library (`net11.0`) · **Path:** `packs/tools/LouisAgent.Packs.Triage/`

![The triage pack: the error feed, a run's steps, typed endings, a person and a run read back, and the departments](diagrams/LouisAgent.Packs.Triage.svg)

An agent team that triages a service's errors needs what every department's workflow needs and no agent should hold
itself: where the errors come from, where a run's steps are kept, a typed way to say what it found or decided, a
person to raise a case to, and a way to read a run back. This pack holds those, as tools and records, so the
identities that use it stay markdown and the workflow stays a page of code (F106.3.1). The feed and the departments
are the workflow's to read, not the model's, so they are records and readers, never tools.

## What it holds

| Part | Does |
|---|---|
| `Feed/IErrorFeed`, `JsonLinesErrorFeed`, `ServiceError` | The errors not handled yet, one by its id, and the mark that one was handled, kept in a file beside the log so it survives a restart; a JSON-lines log today, a tracker's webhook later (F100). Moved from the orchestrator, which reads it from here |
| `Runs/ITriageRecorder`, `FileTriageRecorder`, `TriageRun`, `Steps/TriageStep` and its three enums | A run is its steps in order (who did what, in plain words, and why, with the time, a typed record as JSON behind a decision step, and the outcome on the last). The file recorder is one JSON-lines file per run under `Packs:Triage:Runs`, written by wire names; F106.3.3 adds one on the saved conversations' store |
| `Tools/TriageTools` | The roles' typed endings: `ReportInvestigation` (where, cause, area, confidence), `ReportReview` (happy, reasons), `DecideCase` (ignore, investigate, person, auto-fix, hand-off; why, quoting the runbook's row; its description says a hand-off ends the run as handed off, with no address needed). Each value is parsed once into its enum, a bad one refused as text with the choices, a good call saved as the run's next step with its record |
| `Tools/RunTools` | `ReadTriageRun`, a run as one line per step with how it ended, for the guide, a person or the manager; `RaiseToPerson`, the case with the run so far written under `Packs:Triage:People`, and the step that says so. In an eval's trial both take an unknown run as new, as the roles' tools do |
| `Messages/Holes/` | Each message's holes as a named record, in `Runs/` (a run read back, a step saved) and `Cases/` (a reason missing, a choice refused, a case raised) |
| `Tools/Results/` | `Investigation`, `Review`, `CaseDecision` and their enums `DepartmentArea`, `Confidence`, `CaseDecisionKind` |
| `Departments/Department`, `DepartmentsFile` | A department as configuration: its repository, its error log, where its people read; read from `departments.yaml` with every path absolute against the file, a bad or repeated name refused. Its coder is held to its repository by `WorkspaceBoundary`, which a test proves |
| `PlainId` | The one rule for an id from outside: letters, digits, dashes and underscores, up to 64, since ids end up in branch names, commit messages and file names |
| `TriagePack`, `TriageToolset`, `TriageOptions`, `Messages/TriageToolMessage`, `skills/triage/SKILL.md` | The pack: one toolset, `triage`, both tool classes over one recorder, off until its two settings are set, its calls one at a time since they write; the guide; the texts, pinned by a golden |

## What its tools do to the world

`ReadTriageRun` reads a run back, so its `[ToolEffect]` says read-only, idempotent and closed-world. The other five
write on this machine. `SortCase`, `ReportInvestigation`, `ReportReview` and `DecideCase` each add a step to the run
and overwrite nothing, so none of them is destructive. `RaiseToPerson` writes a case file and adds a step too, but a
case raised again in the same run rewrites its file, the summary and the reason a person is needed replaced, so it is
declared destructive. None is idempotent, since a second call adds a second step. None reaches outside the machine:
raising a case to a person writes a file a person reads, and sends nothing.

## What the audit keeps readable

The audit record keeps each argument of a call as a keyed hash unless the tool marks it `[ReadableInAudit]`. All six
tools mark only `runId`, which finds the run. The rest stays hashed: the department a case was sorted to, the area,
kind and confidence, the review's `happy` and its reasons, and every summary, why, where, cause and reason. The run's
own file already keeps each accepted choice, as the typed record behind its step, so the audit line needs only the
run's id to lead a person there. `happy` is a flag, but a verdict rather than how the call ran, which
[Build a pack](../../../src/docs/guides/build-a-pack.md#say-what-the-audit-may-keep-readable) says is never marked.

## The settings

| Setting | Means |
|---|---|
| `Packs:Triage:Runs` | The folder a run's steps are written under, one file per run |
| `Packs:Triage:People` | The folder a case raised to a person is written in, until a department's own endpoint names where its people read |
| `Packs:Triage:Departments` | The departments file, whose names the sorter may send a case to |

Unset, the toolset reports them missing and stays off. The departments file itself is the workflow's, not the
pack's: `demos/louis-agent/config/departments.yaml` names the code department on the sample service and an ops
department for the hand-off (F106.3.5).

## Why this way

A role ends its work with a typed tool call, not a rule in its prompt, because that's what makes its answer a record
the code can check. Prose read by a pattern was the orchestrator's way, and a line the pattern couldn't read became
"unknown" and was never tried again.

A bad value is refused as text, never as an exception. It comes back with the choices named, so the model corrects
itself, and a call served over MCP behaves the same way.

The run id is a parameter. A tool reads nothing from the session, so the same tools serve a role's session, a person
at the terminal and the guide in the site's corner. And there are two tool classes in one toolset: the decision tools
and the run tools are kept apart by what they're responsible for, each under the size limit, while the model sees one
toolset.

*Decided in:* [ADR 0028](../../../src/docs/adr/0028-packs-stay-convertible-to-mcp.md),
[ADR 0034](../../../src/docs/adr/0034-code-a-person-can-maintain.md),
[ADR 0080](../../../src/docs/adr/0080-a-tool-when-it-improves-the-prompt.md).

## In pictures

![How it works: the workflow reads the feed, the roles end with typed tools, and every step is written to the run](diagrams/LouisAgent.Packs.Triage-flow.svg)

![An investigation reported: a bad value comes back with its choices, a good one becomes a step on the run](diagrams/LouisAgent.Packs.Triage-sequence.svg)

![The types: two tool classes over one recorder, the run and its records, and the feed the workflow reads](diagrams/LouisAgent.Packs.Triage-interface.svg)

## Tests

`packs/tests/LouisAgent.Packs.Triage.Tests`: the feed over a small log; the recorder (steps saved out of order come
back in order with the outcome, a bad id throws, the line reads by wire names); the decision tools (a good call reads
back as the record, the refusals write nothing); the run tools (the read, the raise, the refusals); the departments
(absolute paths, a bad or repeated name refused, the demo's file reads, a department's coder cannot touch another's
repository); the pack's shape; the texts' golden. Convertibility to MCP is held by Puls's `PackConvertibilityTests`
for the packs Puls loads; this pack joins the coding demo's catalogue in F106.3.2, where the same check holds it.

---
[Docs index](../../../src/docs/README.md) · Related: [Projects](../../../src/docs/projects/README.md)
