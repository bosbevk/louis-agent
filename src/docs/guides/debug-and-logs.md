# Debug and logs

> **How-to.** Find what the agent did: the tool log, the run files, the usage ledger, and the Docker habits that keep
> a rebuild honest. **Elsewhere:** how the messages and logs are built in
> [core's guide](../../engine/LouisAgent.Core/CLAUDE.md#messages-and-logging); the ledger's design in
> [ADR 0007](../adr/0007-measure-every-request.md).

![Finding what the agent did: the tool log on stderr, the run files, the traces and the dashboard, the usage ledger, and the Docker habits](diagrams/debug-and-logs.svg)

## Logs

Every tool call is logged, on stderr unless you turn that down (below), as `[TOOL] -> Name(args)` when it starts and
`[TOOL] <- Name: result` (or `failed: …`) when it ends. By default the arguments, the result and a failure's quoted
reason show only as hashes and lengths (`area=#3f9c0a1b2d4e (10)`). So a log tells you what ran and how it ended, but never what the user typed.
A name the tool doesn't declare is the model's own words, and could be an email address, so those names are never
written: they show as one count and one hash after the rest, as `undeclared(2)=#9b1e04c7a2f3 (31)`. The arguments'
part of a line stops at 2,000 characters and ends with `...` where it was cut. `Agent:LogContent` set to `full`
shows the values, and is for your own machine only.

In Docker the logs are kept in `logs/`, and `docker logs louis_agent_api` shows the API's. With `Agent:LogDirectory` set,
each process writes its run file there. The orchestrator's lines are tagged `[orchestrator]`, and louis-agent's
progress under it `[louis-agent]`.

To keep the ordinary lines off the console, set `Agent:ConsoleLog` to `warnings`. Warnings and errors are always shown.
The `[TOOL]` lines are then only in the run file, so set `Agent:LogDirectory` too, or, without a collector, they are
kept nowhere. What an MCP server's start says isn't in the run file.

Set `OTEL_EXPORTER_OTLP_ENDPOINT`, the standard OpenTelemetry setting, and every log line also goes to that collector.
Each template's holes arrive as fields, and the host is named by `OTEL_SERVICE_NAME`, or else its project's name.
`OTEL_EXPORTER_OTLP_PROTOCOL` picks gRPC (the default) or `http/protobuf`. The JSON-lines records stay out of it.

The traces go to the same collector. Every turn is a span, `invoke_agent {agent}`, named for the agent (its role, or
the default mode) and tagged with its session, host, turn, run and task. Inside it is a span for each model request
and each tool call, and no span carries a prompt or an answer. A crash is one `[FATAL]` line with its stack, and the
last lines and spans still get out. A failed task that nothing awaited is one `[ERROR]`.

The ACP and MCP servers talk to their client over stdout. That's why every log goes through `ILogger`, and what it puts on
the console goes to stderr.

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
`format-4/`, one file a month, `audit-YYYY-MM.jsonl`, with the lock files beside them: one for each process that has
the record open, plus `append.lock`. A gone process's lock file stays until the next start clears it away, once a
line names that process and its file can be taken; one that died before its first line keeps its file. An earlier
format's lines stay where they were written: files at the audit folder's top, `audit-YYYY-MM.jsonl` with no format
folder around them, are format 1, and `format-2/` and `format-3/` folders beside `format-4/` hold formats 2 and 3.
No build of today reads any of them, so a new build starts a chain of its own in `format-4/`, and the old ones are
safe to delete once no older build runs and no rollback past format 4 is wanted. A host whose `Agent:AuditStore` is
`mongo` keeps the record in a database instead; *The audit record in MongoDB*, below, says where. The host refuses to start when a link lies anywhere on the
way to that folder, naming the link, since the record would be written wherever the link leads.

The host also refuses to start when the audit folder is the agent's workspace, `Agent:WorkspaceRoot`, or lies inside
it, once every link and junction on the way to either is followed, since the agent's file tools could then change the
record. So in development each program's `appsettings.Development.json` names a folder beside the clone, never in
it: `louis-agent-audit/coding` for the coding hosts, `/orchestrator`, `/starter`, `/site` and `/framework` for the
others. A second checkout beside the first, a clone or a git worktree, reaches the same `louis-agent-audit` folder,
so their writers share one family folder, all appending to the same month's file, one chain, each with a lock file of
its own. A Claude Code worktree is one folder deeper, under `<clone>/.claude/worktrees/<name>`, so its relative path
lands in `<clone>/.claude/worktrees/louis-agent-audit/<family>`: outside that worktree, so its own host starts, but
inside the main clone, where a host run from the main clone can change it with its file tools until those tools refuse
writes under `.claude/` (FX417), and where the verifier run on the folder beside the clone doesn't find its lines.

The check compares paths after following every link and junction, so it can't see one folder reached by another name
that no link records: the same host folder mounted twice, as a compose file's bind mount of `../logs` is also inside
the clone it mounts at `/workspace`, which is why the coding services keep their record in the volume `audit` at
`/audit`; a Windows short name such as `PROGRA~1`; a `subst` drive; or a network path. No program's settings use one.

The folder outside the workspace keeps the record from the file tools only. On Windows in development the agent's children run as you, so a shell command could
still change it: a Windows record is not tamper-resistant against an agent that can write to the workspace, and the
verifier says every Windows writer's lines are not independent evidence.

Each line names whom its host let in. The CLI, a chat or a one-shot run from a script, and the ACP server in Rider
name the person at this machine, by the operating-system account the host runs as. The API names its key as a shared
key, `Api:ApiKey`, a signed-in person by their account, and a visitor the open door let in by the visitor's day tag.
The MCP server names its key over HTTP, `Mcp:ApiKey`, and the person at this machine over stdio. The orchestrator names
no one and gives the error it triages as each turn's cause. A host whose `Auth` is off names no one, so its lines say
*unattributed*, and it won't start while `Agent:AuditHashKey` is set. A file that ends in a
torn line, from a write cut off part way, is never written to again, and the month carries on in
`audit-YYYY-MM.2.jsonl`.

Each line says what it is: `"kind":"call"` for a tool call's start or end, `"kind":"decision"` for a decision about a
call, and `"kind":"writer"` for a writer's claim. Every host writes its claim first when it opens the folder: its OS
family, the file system it read the folder as, and what it asserted a flushed write gives there. It's an assertion,
not proof the disk did it.

A call's line also says who acted and why, in its `attribution`. `agent` is the agent whose turn made the call.
`principal` is whom the call was for, exactly as the host named it: a visitor, a shared key, an account, or the person
at this machine, and `unattributed` when the host named no one, which is true, since the engine doesn't know. A
visitor's turn always says visitor. `authority` is what let it run: the host's policy by its class name, no policy,
a person's `answer` with its request id, a `remembered` approval with the id of the first request it stands on, or
`ungated` when no tool loop stood in front of it, as for the MCP server. `cause` is why the turn ran, when its host
set one, such as an API message's `cause`; it is never the session's id, and the same turn's ledger rows carry it too,
so a night's calls and their cost can be found together.

A decision line is written where the decision happens, before anything it allows runs. `decided` says what it was:
`refused` or `refusedToVisitor` when the policy turned the call away, `asked` when a person was about to be shown a
request, `approved`, `approvedForThisChat` or `rejected` when their answer took effect, `writtenOver` when their own
words set a waiting request aside, and `remembered` when an approval for this chat let the call through again. It is
joined to its call by the session, the turn, the model's `call` id and the `request` id; a `remembered` line also
names its `firstRequest`. An answer's line holds `answeredAt`, when the person answered, beside `at`, when the line
was written, and the principal is whoever answered. A refusal and an ask keep the call's arguments the way a call's
line does. A request can name a tool the turn doesn't have, when the model misspells one beside a call that needs
approval; its line keeps that name in `tool` when it looks like a tool name, and otherwise only its keyed hash, in
`toolHash`. Two things can leave a line late or missing. An answer whose line couldn't be written goes on the record
with a later turn, which logs a warning while it still can't; its call never runs either way. A late line carries the
session, turn and cause of the turn that wrote it, and `answeredAt` still says when the person answered; the cause of
the turn that asked is on its `asked` line, found by the same `request` id. And after a restart, an
answer the host had saved but whose line wasn't written yet is never written, and a remembered line names no one,
since the saved chat doesn't hold who first answered; the first answer's own line, found by `firstRequest`, does.

Each line is chained to the one before it by its hash, so an edited, removed or reordered line is found by the
verifier, `AuditVerifier.Verify`. Run it with `LouisAgent.AuditCheck`, handing it the audit folder, the one holding
`format-4/`, or a copy of it:

```
dotnet run --project src/tools/LouisAgent.AuditCheck -- ../louis-agent-audit/coding
```

It prints its verdict in words and exits 0 when the chain holds, 1 when it breaks, and 2 when it can't check the
folder at all. It names the first place the chain breaks, a line whose record
can't be read among them, and lists each writer's lines under the claim it had stated. Every verdict also says what it
can't prove: that no lines were cut off the end, how durable a line was beyond its writer's claim, and anything about
an earlier format's files, which it never reads. An earlier record is verified only with a build from before the
next format, by calling its `AuditVerifier.Verify` on a copy: format 1's with one from before format 2, such as commit
599b77445, format 2's with one from before format 3, such as commit 07d216cdc, and format 3's with one from before
format 4, such as commit 720c49fcb. A `format-4` verdict never covers the whole history.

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

### The audit record in MongoDB

A host whose `Agent:AuditStore` is `mongo`, and whose program composes `.MongoAudit()`, keeps the record in the
database `AuditMongo:Url` names, or `louis_agent_audit` when the address names none. The coding API and both sites'
APIs compose it, and each still writes files until its settings say `mongo`. Each line is one document in
`format-4.lines`: its place in the chain as its `_id`, the writer it names in `writer`, and its exact bytes in `line`.
Each writer's lease is a document in `format-4.writers`. Read the lines in their order with `mongosh`:

```
db.getCollection('format-4.lines').find().sort({ _id: 1 })
```

The start log says where it is, as the servers, the database and the collection, never the user or the password:
`Audit record: mongodb://host:27017/louis_agent_audit/format-4.lines; the database acknowledged each write`. That
is all a database writer claims, and its claim line says `mongo` as its store.

Two things happen there that the file store doesn't have. When the database's answer to an insert is lost, the
store reads back the line at the place it tried: its own line there is written, another writer's means it makes the
line again after the new end, and nothing means it sends the same bytes again. When it can't read back, or find its
line at its place, within `Limits:Host:AuditLockTimeout`, it stops the record. A read that fails before anything is sent
refuses only its own call, and the next call tries again. And each writer holds a lease, renewed
by the database's clock a sixth of a lease apart, `AuditMongo:WriterLease` long, 30 seconds by default. A writer that
goes half a lease with no renewal, or finds another host revoked it, stops the record, and every tool of that process
is refused until it starts again; a warning in the log says which. A host that starts while another writer holds a lease waits
up to that lease first, then revokes every writer whose lease has ended and ends their open calls as unknown, the same
as the file store's recovery, and its start log says how many.

A warning at the start that begins `Audit record at …: the address's user may also` names the actions the address's
user may take beyond finding and inserting lines, which an admin's address always draws; swap the address for the
user the setup makes. One that says the rights couldn't be read means the server didn't tell them.

The setup a person runs before the first start makes the collections, the index and that user. For a deployed host,
run it from a clone of the repository at the commit the host was deployed from, as the database's admin; the refusal
of a host whose setup hasn't run gives the command. `LouisAgent.AuditCheck` reads only a folder, so a record in
MongoDB has no verifier a person runs yet. The project's design doc,
[LouisAgent.Core.Audit.Mongo](../projects/LouisAgent.Core.Audit.Mongo.md), has the setup in full, and what a lease
can't prevent.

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
