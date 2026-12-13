# Debug and logs

> **How-to.** Find what the agent did: the tool log, the run files, the usage ledger, and the Docker habits that keep
> a rebuild honest. **Elsewhere:** how the messages and logs are built in
> [core's guide](../../engine/LouisAgent.Core/CLAUDE.md#messages-and-logging); the ledger's design in
> [ADR 0007](../adr/0007-measure-every-request.md).

![Finding what the agent did: the tool log on stderr, the run files, the traces and the dashboard, the usage ledger, and the Docker habits](diagrams/debug-and-logs.svg)

## Logs

Every tool call is logged to stderr, as `[TOOL] -> Name(args)` when it starts and `[TOOL] <- Name: result` (or
`failed: …`) when it ends. By default the arguments, the result and a failure's quoted reason show only as hashes and
lengths (`area=#3f9c0a1b2d4e (10)`). So a log tells you what ran and how it ended, but never what the user typed.
A name the tool doesn't declare is the model's own words, and could be an email address, so those names are never
written: they show as one count and one hash after the rest, as `undeclared(2)=#9b1e04c7a2f3 (31)`. The arguments'
part of a line stops at 2,000 characters and ends with `...` where it was cut. `Agent:LogContent` set to `full`
shows the values, and is for your own machine only.

In Docker the logs are kept in `logs/`, and `docker logs louis_agent_api` shows the API's. With `Agent:LogDirectory` set,
each process writes its run file there. The orchestrator's lines are tagged `[orchestrator]`, and louis-agent's
progress under it `[louis-agent]`.

Set `OTEL_EXPORTER_OTLP_ENDPOINT`, the standard OpenTelemetry setting, and every log line also goes to that collector.
Each template's holes arrive as fields, and the host is named by `OTEL_SERVICE_NAME`, or else its project's name.
`OTEL_EXPORTER_OTLP_PROTOCOL` picks gRPC (the default) or `http/protobuf`. The JSON-lines records stay out of it.

The traces go to the same collector. Every turn is a span, `invoke_agent {agent}`, named for the agent (its role, or
the default mode) and tagged with its session, host, turn, run and task. Inside it is a span for each model request
and each tool call, and no span carries a prompt or an answer. A crash is one `[FATAL]` line with its stack, and the
last lines and spans still get out. A failed task that nothing awaited is one `[ERROR]`.

The ACP and MCP servers talk to their client over stdout. That's why every log goes through `ILogger` to stderr.

*Decided in:* F18 step 4f, [ADR 0009](../adr/0009-message-text-as-enum-templates.md),
[ADR 0064](../adr/0064-observability-through-opentelemetry.md).

## Traces and the dashboard

Start it once, beside the stacks: `docker compose -f demos/louis-agent/docker/docker-compose.observability.yml up -d`, then open
`http://127.0.0.1:18888`. Every container already sends to it. One Puls question shows as one trace: the request
span, `invoke_agent puls`, a `chat` span per model request and an `execute_tool` per tool call, and nested under the
tool call that handed it over, the cook's own `invoke_agent`. The *Structured logs* tab has the same turn's lines,
each template hole a field, filtered by `service.name`. It keeps everything in memory: a restart forgets it. For
Rider and `dotnet run`, set `OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317` in the run's environment, in the
launch profile or the shell. With the dashboard
down, everything works as before and no error line appears.

## What to log at which level

The why is [ADR 0064](../adr/0064-observability-through-opentelemetry.md).

| Level | Means | Ours, examples |
|---|---|---|
| **Critical** | The process can't go on | an unhandled exception at the top of a host, a store that won't open |
| **Error** | One operation failed; the process goes on | a turn failed on the API, a run exited non-zero, a request 500, a task nobody awaited |
| **Warning** | Unexpected, but handled | a retry, a tool result cut to size, a price missing, a check that threw (Unknown) |
| **Information** | A milestone a person wants later | session opened, run started, turn done in N s, the file logging to |
| **Debug** | A decision, for the developer | which toolset, a cache hit, which provider strategy |
| **Trace** | Everything, never on in production | the raw request |

Log an exception once, where it's handled, with the exception object itself, never `ex.Message` alone. Every line is
structured: a template with named holes, which the message enums already are. A file's levels are put right when the
file is touched, with no sweep across the code, the Boy Scout Rule, the way ADR 0057 does it.

*Decided in:* F52.

## The usage ledger

Every model request is in `usage-YYYY-MM.jsonl`, in the folder `Agent:LogDirectory` names (tokens, cost, host, session, turn, fix and run; no
prompt text). Total one with:

```bash
dotnet run --project src/tools/LouisAgent.UsageProbe -- --ledger logs/usage-YYYY-MM.jsonl
```

## The audit record

Every tool call is also in the audit record, apart from the logs and the ledger: what was called, its effect and
whether that was declared or assumed, what it was given, and how it ended, but never its result. What it was given is
mostly hashes. Each argument the tool declares is a typed entry with its keyed hash and its length in bytes, and its
value is kept readable only where the tool marks it `[ReadableInAudit]`, up to 256 characters, never a value holding
`://`, and never anything in a visitor's turn. Keys the tool doesn't declare are only counted and hashed. The packs
mark the fields that name what a call worked on, such as a workspace path, a branch, a project or a run's id, so
those read as plain text in an operator's turn, while a file's contents, a message or a search's words stay hashes.
Each pack's design doc lists what its tools keep readable.

You can still match calls without any key: under one `hashKeyId`, two equal hashes mean the two calls sent the same
value. Checking a value you already know is another matter, and it works only when the host set `Agent:AuditHashKey`.
The hash is HMAC-SHA-256 under a 32-byte key split from that setting with HKDF-SHA-256 (no salt, the info
`audit argument values`), taken over the value's bytes as the record hashes them: a text as its UTF-8, a number as
its JSON token, a flag as `true` or `false`, and an object or a list in .NET's compact JSON. In code that is
`AuditHashKey.Of(options).Hash(bytes)` with the host's settings. No tool or route does it for you. When no key is
set, each run makes its own and never writes it down, so nobody can hash a value to match that run's lines, not even
while it runs.

The record lives in the audit folder: the one `Agent:AuditDirectory` names, or, when that is blank, an `audit/` folder
of the folder `Agent:LogDirectory` names. Inside it, the lines of this build are in a folder named for their format,
`format-2/`, one file a month, `audit-YYYY-MM.jsonl`, with the lock files beside them: one for each process that has
the record open, plus `append.lock`. A gone process's lock file stays until the next start clears it away, once a
line names that process and its file can be taken; one that died before its first line keeps its file. Files at the
audit folder's top,
`audit-YYYY-MM.jsonl` with no format folder around them, are format 1, written before format 2; no build of today reads
them, and they are safe to delete once no older build runs. The host refuses to start when a link lies anywhere on the
way to that folder, naming the link, since the record would be written wherever the link leads. A file that ends in a
torn line, from a write cut off part way, is never written to again, and the month carries on in
`audit-YYYY-MM.2.jsonl`.

Each line says what it is, `"kind":"call"` for a tool call's start or end and `"kind":"writer"` for a writer's claim.
Every host writes its claim first when it opens the folder: its OS family, the file system it read the folder as, and
what it asserted a flushed write gives there. It's an assertion, not proof the disk did it.

Each line is chained to the one before it by its hash, so an edited, removed or reordered line is found by the
verifier, `AuditVerifier.Verify`, which no program prints yet; a test or your own code calls it. Hand it the audit
folder, the one holding `format-2/`, or a copy of it. It names the first place the chain breaks, a line whose record
can't be read among them, and lists each writer's lines under the claim it had stated. Every verdict also says what it
can't prove: that no lines were cut off the end, how durable a line was beyond its writer's claim, and anything about
the format-1 files at the top, which it never reads. A format-1 record is verified only with a build from before
format 2, such as commit 599b77445, by calling its `AuditVerifier.Verify` on a copy; a `format-2` verdict never covers
the whole history.

The format's folder also holds lock files, and they matter. `append.lock` is taken for each write, so two processes never take
the same next line. Each process that wrote has its own `writer-{id}.lock`, held for as long as it runs, and its
records name it. At start, recovery asks those locks whether a call left open was its writer's last: a lock it can
take means that process is gone, and the call is ended as unknown. So never delete a lock file a record names, or
copy the folder without them: recovery then can't tell, and stops the host rather than guess. The lock files of
processes long gone pile up, and nothing clears them yet.

While a host runs, it remembers the last line it wrote. If the record's end is ever found below that line, the
record went back under it: someone moved the folder aside and laid a fresh one in its place, or cut its files. The
host then stops the record, and with it every tool, until it starts again, and the error names the line it had
reached and where the end is now. That check has its limits. An exact copy of the record laid back in place looks
the same as the real one, and a cut made while no host runs is found by no one, since the hash chain finds an edit
but not a cut end.

In the containers the record isn't in the `logs/` folder you see. Each stack keeps it in a named volume mounted at
`/audit`, `audit` for the coding stack and `site-audit` and `framework-audit` for the two sites, and each program's
`appsettings.Docker.json` names `/audit` as its `Agent:AuditDirectory`. The volume has a place of its own, beneath no
folder the agent's shell and file tools can change, so no rename in the logs folder can move it into their reach.
Read it with `docker cp`, as `docker cp louis_agent_api:/audit ./audit-copy`.

**A local run on Windows is not tamper-resistant.** Run from Rider, a host of the coding demo writes its record under
`demos/louis-agent/logs/`, inside the repository, which an agent with write access to the workspace can change. Its
records must not be presented as independently trustworthy evidence. Windows also gives a weaker guarantee for a
flushed write than a Linux disk, and the start log says which facts hold.

## Docker

After changing the web app or the API, rebuild the `api` image. After changing core, rebuild every image you use. A
Rider chat keeps its container until you start a **New Chat**.

After changing a key in your user secrets, run the stack's `docker/settings.ps1` to write its secrets file again,
then recreate the containers with the stack's `docker/up.ps1 up -d`. A `restart` keeps the old
environment, so the new key never arrives. A changed prompt is a change to whatever project embeds it, so rebuild the
images that use it.

Every image rebuild leaves build cache behind. One day of rebuilds filled Docker Desktop's disk with 120 GB of cache
and stopped its engine. `docker system df` shows how much there is, and `docker builder prune -af` clears it safely;
the next build simply caches again. If the daemon stops answering, restart Docker Desktop first.

---
[Guides](README.md) · [Docs index](../README.md)
