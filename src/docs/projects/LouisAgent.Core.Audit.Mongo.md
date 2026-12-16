# LouisAgent.Core.Audit.Mongo — design

> **Kind:** library (`net11.0`) · **Path:** `src/engine/LouisAgent.Core.Audit.Mongo/` · **References:**
> LouisAgent.Core, MongoDB.Driver · **Used by:** the coding API's program and both sites' API programs, which compose
> it with `.MongoAudit()`, each still writing files until its settings say otherwise

![The MongoDB audit store, and its parts: one document per line, a writer's lease, recovery, and a person's setup](diagrams/LouisAgent.Core.Audit.Mongo.svg)

## Purpose

Every tool call the agent makes goes into the audit record, a chain of lines where each line names the hash of the
one before. Core keeps that record in files by default. This library keeps it in a database instead: MongoDB, or
Azure DocumentDB, which speaks MongoDB's protocol. A database lets several processes on several machines write one
record together, which a folder on one machine's disk can't.

It sits behind core's store seam, `IAuditStore`, the same one the file store fills. So the chain, the envelope of
each line and the rule that a failed write stops the record are core's, unchanged, through `ChainedAuditSink`. What
this library adds is where a line goes and how many writers can share the record safely. A host opts in by naming it
on the builder, `agent.MongoAudit()`, and then choosing it with the setting `Agent:AuditStore`, `mongo` instead of
the default `file`. Core on its own names no database.

The rest of this doc walks through a line being added, what happens when an answer from the database is lost, how a
writer proves it is alive with a lease, how the next host to start cleans up after one that died, and the setup a
person runs before the first start. It ends with the settings, the tests and the limits.

*Decided in:* [ADR 0144](../adr/0144-auditable-tool-execution.md).

## How it works

### 1. One line, one document

Each line of the record is one document in the collection `format-4.lines`. The document holds the line's exact
bytes as text, in `line`, the writer its record names, in `writer`, and its place in the chain as its `_id`, counted
from 1. Nothing is rebuilt from the bytes: what is stored is exactly what the hash covers, so reading it back gives
the line byte for byte (`AuditLineDocument`).

The place being the `_id` is what keeps the chain from forking. MongoDB keeps every `_id` unique and no one can drop
that index, so two writers can never both put a line at place 12. The collection is named for the record's format,
as the file store's folder is, so lines of another shape would go in a collection of their own and never share a
chain.

### 2. Adding a line

Here's the path of one line, from a record to a written document.

![Appending one line: the gate, the lease, the end read, the insert, and what each answer leads to](diagrams/LouisAgent.Core.Audit.Mongo-flow.svg)

Every store a process makes on one collection shares one writer, `MongoAuditWriter`, kept per server, database and
collection (a Multiton). The writer has a gate, so inside a process one line is added at a time and the process never
races itself. A line first waits at that gate. That wait is the one thing a caller's cancellation can stop, and it is
bounded by `Limits:Host:AuditLockTimeout`, 30 seconds by default. A wait past the limit is refused, and since
nothing was written, the sink stays ready for the next call.

Inside the gate, the store checks that its writer's lease is still held (part 4), then reads the end of the record,
the line with the highest place, under a majority read, so it sees only what most of the database's copies hold. That
read gets what is left of the limit too. When the server doesn't answer it in time, drops the connection or can't be
reached, the line is refused before any insert, and the sink stays ready for the next call: no line was sent, so nothing
is unknown about the record. If the end isn't a whole line, nothing is ever written after it. The new line is made
after that end and inserted at the next place, with a majority, journaled write: the database answers only once most
copies hold it on their journal. What is left of the limit bounds only how long the database waits for its copies,
the write's `wtimeout`; how long the store waits for the answer itself is the client's socket timeout, which the
store sets to the limit whatever the address says, so an answer slower than that counts as lost (part 3). The insert
gets no caller's token, so it is never cut off half way by someone giving up.

Once a line is known to be in, because the insert was answered or a read-back found its bytes, the store checks its
lease again before it says so. A lease that ran out while the answer was on its way stops the record, the line in and
no tool run on it, so a line reported written always landed under its lease.

If another process took that place first, the insert is refused as a duplicate key. The store then reads the new
end, makes the line again after it, and tries once more, until the limit passes. This is optimistic concurrency,
Martin Fowler's Optimistic Offline Lock: no lock is held across processes, and a clash is found by the unique place
instead.

### 3. A lost answer is read back

Sometimes the store sends an insert and never hears back: the connection drops, the time runs out, or the database
says it couldn't reach enough copies in time. Any of these can happen after the line went in, so the store can't
guess. It reads back the line at the place it tried, under a majority read. Its own bytes there mean the line was
written. Another writer's line there means the place was taken, so the line is made again after the new end. Nothing
there means the same bytes go in again at the same place, which the unique `_id` makes safe to repeat. This is
Microsoft's Idempotent Consumer pattern, with the place and the bytes as the key.

While the server can't be reached, the read-back asks again a short pause apart. If it can't read back within the
limit, the record stops: whether the line is there is unknown, and nothing may be written after a line that might not
exist. A call that reaches the limit after a lost answer, its line not yet found at its place, stops the record the
same way, since that line may still land. Only a line never sent is refused with the sink still ready, at the limit or
when the read before it fails.

For the same reason the store turns off the driver's own retried writes, whatever the address asks for. On
DocumentDB, a retry hides a lost answer from the store: the retry finds the store's own line, reports it as taken,
and the line would be written twice. With retries off, every lost answer reaches the store's read-back, the same way
on every engine.

### 4. A writer's lease

A database has no process lock the way a file does, so a writer proves it is alive with a lease, a promise that runs
out unless it is renewed. Each writer has a document in `format-4.writers`: its id, when it last renewed, set by the
database's own clock with `$currentDate`, how long its lease lasts, and whether another writer has declared it gone.
The document is made when the store is made, before any line can name the writer, and the writer renews it a sixth of
a lease apart, only where it isn't revoked (`WriterLease`). A renewal the database doesn't answer within half a lease
is given up, so the next one can be sent.

The writer is careful about its own lease. It counts it as held only until half a lease after the moment its last
successful renewal was sent, by its own clock. Counting from before the send, and only half, means neither a slow
answer nor a clock running at another rate lets it think it holds a lease the database has already let go; this is
the conservative client lease of Google's Chubby lock service. Before every insert it checks: if a renewal found it
revoked, or half its lease has passed with no renewal, it refuses, and the sink stops the record. The process has to
start again.

A lease is weaker than the file store's lock, and it is worth saying plainly how. A writer that is alive but paused
longer than its lease, by a long garbage collection or a frozen virtual machine, can be declared gone by another
host. Its open calls are then ended as unknown, and when it wakes, a line it was already sending can still land after
that. A slow network can do the same as a pause: an insert held on its way past the lease can land after another host
has ended the writer's calls as unknown, even though the store, checking its lease once the line is in, refuses that
line and stops. Nothing at the insert fences it off.

### 5. A host starts after a writer died

The first thing a host does with the record is open it, and opening is where it cleans up after writers that are
gone.

![A host starts after a writer died: the writer's document made, the gone writer revoked, its open calls ended as unknown, its checkpoint moved on](diagrams/LouisAgent.Core.Audit.Mongo-sequence.svg)

Inside its writer's gate, the store first waits out the other writers' leases. If any writer not yet revoked still
holds one, it asks the database how long the longest of them has left, by the database's own `$$NOW`, and waits that
long on its own clock, never longer than the longest lease any of them declares. A writer that died a moment before
is then gone by the database's clock, so its calls are ended in this one open, not left for the next host's start;
a live writer renews meanwhile and is left alone. The cost is that a host starting beside a live writer starts up to
one lease later.

Then it reads every other writer's document. One that doesn't read as a lease stops the open, writing nothing, since
whether that writer lives is unknown and a guess could end a call still running. Then it revokes every writer whose
renewal and lease end before the database's own now, judged in the database with `$expr` and `$$NOW`, so no host's
clock decides it (`MongoRecovery`). The wait aside, every read and the revocation run within
`Limits:Host:AuditLockTimeout` by the store's clock. A server that doesn't answer in time, drops the connection or can't
be reached stops the open with no line written, since which writers are gone and which calls are open is then unknown. A
revocation may have landed, and is safe to make again. At a host's start a refused open stops the start, so the host is
started again once the database answers.

For each revoked writer it looks for calls that began and never ended. It reads that writer's own lines through the
index `writer_1__id_1`, from just after its checkpoint, `settledThrough`, and keeps the starts with no end among them.
An end can be written by another writer, though: the host that recovered it earlier wrote the unknown end under its
own name. So for any start still open, the store reads the record on from the oldest of them and pairs every end to
its start by the call's operation, whoever wrote it, with core's `OpenCalls`, the same pairing the file store uses.

Then it writes this writer's claim, once per process, saying it is a database store that asserts only that the
database acknowledged each write. After the claim it writes an unknown end for each start still open, in order, and
last raises each gone writer's checkpoint to the last of its lines it read, never lowering it, within a limit of its
own; past it the record stops, since the ends are already in. A recovery that stops half way, before the checkpoint,
ends nothing twice the next time, because the read on finds the ends it already wrote. And a start a paused writer lands after its checkpoint is found at the next open.

### 6. The setup a person runs

The store's own user can't make a collection or an index, so a person makes them once before the first start, as the
database's admin, with the setup script `Setup/audit-mongo-setup.js`. For a deployed host, run it from a clone of the
repository at the commit the host was deployed from, as the database's admin, since the command names the script by
its path in the repository:

```
mongosh "<the admin's address>/louis_agent_audit" --eval "var format='format-4', user='audit_writer'" --file src/engine/LouisAgent.Core.Audit.Mongo/Setup/audit-mongo-setup.js
```

It makes the two collections of the format, `format-4.lines` and `format-4.writers`, and the index
`writer_1__id_1` on a writer and a place, which recovery reads one writer's lines through. It makes a role in `admin`
that may find and insert lines, and find, insert and update writers, scoped to those two collections, and a user with
that role. So the store's user can add and read lines and keep its lease, but never change or delete a line, and
never make or drop an index. Whoever holds its address can do as much, and that is more than it sounds. Since it may
update any writer's document, it can change any writer's lease and checkpoint: it can stop a live writer by revoking
it, or hide a gone writer's open calls from recovery by raising its checkpoint. Since it may insert lines, it can
block every append with a document above the end that isn't a line. What it can't do is change or delete a line
already written. The script asks for that user's password at mongosh's prompt, so it is never typed on a
command line or kept in shell history. It can run again: what is there is kept, the role is granted its privileges
again, which only adds, and an existing user is given the role without its password changing. It never shards the
lines, since the unique `_id` keeps one line per place only on a collection that isn't.

A store won't start where the setup hasn't run. Before anything else, `Create` asks the database for the two
collections by name, as the store's user may, and finds through `writer_1__id_1` by its name. A missing collection of
the two, or a missing index, stops the host, naming what is missing and the command above (`AuditIndexes`). A new
format needs the setup run again for its collections before a host of that format starts.

Then the start asks the server which rights the address's user holds, with `connectionStatus`, and logs a warning
naming every action beyond finding and inserting lines that reaches them, granted on the lines' collection, its
database, any database or the cluster. An address that signs in as an admin is named that way at every start, so it
is seen and swapped for the setup's user. Where the server doesn't give the list, the warning says the rights
couldn't be read. The start never refuses on what it finds, and the warning never names the user (`StoreRights`).

The role and its refusals are proved on MongoDB 7.0 by the tests. DocumentDB Local, the image CI runs, can't store a
privilege scoped to a collection, so it can't prove them there. On Azure DocumentDB they have not been checked yet. Microsoft's page on its role-based
access says it has `createRole`, `grantPrivilegesToRole` and `createUser` with `passwordPrompt()`, which is all the
script uses, but until the script is run there and its user is refused an update, a delete and an index, treat the
role on Azure as unproved and check it once before a host there writes its record.

### 7. Where the address lives

The address names the store's own user and password, so it is a secret. It is read only from `AuditMongo:Url`, given
through the environment as `AuditMongo__Url` or a vault, never from a file in the repository. A child process the
agent starts never sees it, because a child's environment drops every name holding `__`, as it does every host
setting. No log or refusal holds it: the store names its place as the servers, the database and the collection, and
a refusal of an unreadable address leaves the address out.

These are the types involved:

![The types: the store behind core's seam, the part and its settings, and inside, the writer, its lease and recovery](diagrams/LouisAgent.Core.Audit.Mongo-interface.svg)

## Structure

The place to look things up.

```
src/engine/LouisAgent.Core.Audit.Mongo/
├── MongoAuditStore.cs        # IAuditStore made real: the start, the turn, the end's read, recovery at open
├── AuditLinePlacer.cs        # one line put at its place: the insert, a lost answer read back, the lease checked again
├── MongoAuditOptions.cs      # the AuditMongo section: Url, WriterLease, the database when the address names none
├── MongoAuditPart.cs         # MongoAudit() on the builder: binds the section, checks it, composes the mongo opener
├── Config/MongoAuditChecks.cs  # the settings checked before the store opens, only when Agent:AuditStore is mongo
├── Lines/                    # AuditLineDocument (one line, its _id its place), AuditIndexes (the start check)
├── Writers/                  # MongoAuditWriter (one per collection in a process), WriterLease, WriterDocument, MongoRecovery
├── Rights/                   # StoreRights (the start's warning of rights beyond the store's), GrantedPrivilege
├── Messages/                 # MongoAuditErrorMessage, the refusals; MongoAuditLogMessage, the start's warnings; their holes
└── Setup/audit-mongo-setup.js  # the setup a person runs as the admin
src/tests/engine/LouisAgent.Core.Audit.Mongo.Tests/              # the settings' checks and the part
src/tests/engine/LouisAgent.Core.Audit.Mongo.IntegrationTests/   # the driver's proofs, the store, leases, recovery, processes
```

The library isn't a package: nothing outside this repository needs it yet.

## Configuration

| Setting | What it does |
|---|---|
| `Agent:AuditStore` | Core's: `file`, the default, or `mongo`. `mongo` with nothing composed that opens it stops the host, naming the setting and `.MongoAudit()`; `mongo` beside a program's own sink stops it too |
| `AuditMongo:Url` | The address, with the store's own user, a secret given only through the environment. Missing or unreadable with `mongo` stops the host, naming the key and never the address. A database in the address is used, else `louis_agent_audit` |
| `AuditMongo:WriterLease` | How long a writer counts as alive after each renewal, by the database's clock, 30 seconds by default. Outside 5 seconds to 10 minutes stops the host |
| `Limits:Host:AuditLockTimeout` | Core's: how long one line may look for its place, read back included, how long the store waits for any one answer from the database, and how long recovery's reads may take; 30 seconds by default |
| `Limits:Host:AuditRetentionMonths` | Core's. Anything but 0 with `mongo` stops the host, naming both settings: the store keeps every line and its user can't delete one |

The three programs that compose it name `AuditMongo` in their `appsettings.json` at its defaults, the address empty.

## Tests

The tests are in two projects. `LouisAgent.Core.Audit.Mongo.Tests` checks each refusal of the settings names its key
and never the address's user or password, that `file` asks nothing of the section, and that the part composes one
opener for `mongo`. A host built as a program with an unreadable or missing address stops naming the key, and the
store made straight from such an address does the same, with no address in the message or beneath it.

`LouisAgent.Core.Audit.Mongo.IntegrationTests` runs against a real server, on both engines CI holds: MongoDB 7.0 when
`AUDIT_MONGO_TEST__URL` names one, and DocumentDB Local when `AUDIT_DOCUMENTDB_TEST__URL` does, each test on a database
of its own, dropped after it. `DriverProofTests` prove what the store rests on: a duplicate place refused, a write
acknowledged, a line's bytes back byte for byte, the database's clock in a renewal and a revocation, and the start
check's find. `MongoAuditStoreContractTests` derives core's `AuditStoreContract`, the promises every store keeps,
which the file store derives too. `LostAnswerTests` loses an answer through `FaultyNetwork`, a small proxy that reads
MongoDB's wire protocol far enough to cut a connection, rewrite an answer, hold an insert or its answer until the
test lets it go, lose the writers' renewals, or leave reads unanswered or cut off, all at the right moment, so the real
driver meets a real failure. The driver asks a read once more by itself, so a test that wants a read to fail stalls or
cuts every one. `WriterLeaseTests` and `MongoRecoveryTests` hold the lease, its check once a line is in, and
recovery, each read of it bounded by the limit. `AppendAcrossProcessesTests` and `RecoveryAcrossProcessesTests` race
and kill real writer processes through `LouisAgent.Audit.TestHost`: a killed writer's start is ended by the open right
after, and a live writer delays an open by at most one lease. `MongoHostTests` builds a whole host on the store, and a
setting the checks refuse stops it before anything is written; `MongoStartRightsTests` hold the start's warning of an
admin's rights on both engines. `StoreUserProofTests` and `MongoAuditStoreUserTests` prove the role, on MongoDB only,
and `SetupScriptPrivilegesTests` hold that the setup script grants exactly the privileges those tests prove. Core's
`AuditMongoSetupScriptTests` hold that the setup script takes no password and never rewrites a role.

## Limits and plans

A writer alive but paused past its lease can be declared gone, and its later lines still land (part 4); a slow network
can do the same, a refused line landing after its writer's unknown end. A host that starts while another writer is
alive waits up to that writer's lease before it opens (part 5). Two hosts starting at the very same moment can both
recover one gone writer and both write an unknown end for the same call; both say unknown, and nothing pairs ends, so
the count of recovered calls may read high. Every writer's document stays in `format-4.writers`, and each start reads
them all. On a database with several copies, a line on the main copy but not yet held by most of them is invisible to
the read-back, so a call whose answer was lost reaches the limit with its line not found, and stops the record rather
than be refused, since the line may still be held later; neither test engine runs several copies.

`LouisAgent.AuditCheck` reads only an audit folder, so a record kept here has no verifier a person runs yet.

## Related docs

[LouisAgent.Core](LouisAgent.Core.md) · [Debug and logs](../guides/debug-and-logs.md#the-audit-record) ·
[Safety](../catalogue/safety.md) · [ADR 0144](../adr/0144-auditable-tool-execution.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Plans](../plans/README.md)
