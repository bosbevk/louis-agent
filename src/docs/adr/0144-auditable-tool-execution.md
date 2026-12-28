# 0144. Auditable tool execution: one record of what an agent did, written before effects

**Status:** Accepted · **Date:** 2026-12-07 · **Recorded:** 2026-12-07 (F42.3, Louis's ten picks of that day for
the parent, his picks A to I for F42.3.1, and his weaker contract for Windows after the spike) · **Amended:**
2026-12-07 (Louis's picks on the outside review of #697: the full guarantee is conditional on the storage stack,
and the verifier can't establish the guarantee a record was written under; his pick on the boundary review of #697:
the audit store is mounted apart from every path the agent's tools can change); 2026-12-08 (F42.3.2, Louis's picks
7, 11 and 15: what is kept of an argument, each record's kind and schema, the format's folder, and the writer's
claim); 2026-12-13 (F42.3.5, Louis's answers of that day and his picks during its build: decisions on the record
where they happen, the attribution on every line, the cause per turn, a made-up tool name readable only when
tool-shaped and its hash in a field of its own, and a late answer retried without stopping a turn); 2026-12-14
(F42.3.3, Louis's answers of that day and his picks during its build: whom each host names, the record kept outside
the workspace, an open host refused with a lasting hash key, and every host proving it); 2026-12-17 (FX432, Louis's
picks: an effect cut off at its time limit reports itself unknown, beside the text its model reads, and a look-up on
the way to the work is not the effect) · **Builds on**
[0004](0004-arguments-as-data.md) and [0005](0005-guard-the-context.md)

![0144 at a glance: every tool call goes through one audit record, kept apart from the ledger and the logs; an effect's start is on the disk before it runs; with no sink no tool runs; an effect whose end is lost is unknown, never failed; the chain finds an edit but not a cut end; a record is not an approval](diagrams/0144-auditable-tool-execution.svg)

## Context

An agent that changes things on its own needs a record of what it did that nobody, the agent least of all, can
quietly lose or rewrite. Before this, the framework had none. The usage ledger says what a turn cost, the logs say
what a process was doing, and neither says which tool ran, whether a change it made really happened, or what a
crash in the middle of one left behind. The first product on the framework, a night watcher whose agent may sound
a siren alone, can't act inside rules set beforehand without one, and a recovery that retries an action needs it to
tell an action that never ran from one that may have.

Three things made the choice hard. A call that changes the world can be cut off after it acted and before anything
says so, so "it threw" can't mean "it failed". A record the agent's own process writes can be edited by whoever owns
that disk, so a hash chain finds an edit but can't prove nobody tampered with the whole history. And the places a
tool is called from are several: the model's tool loop, the MCP server, a free replay. Only one place sees them all,
the registry that adds each tool to the engine.

## Decision

Every tool call an engine makes goes through one audit record, written by core and kept apart from the usage ledger
and the logs. The host only says where.

- **Every call, and an effect's start first.** The registry wraps each tool it adds in the audit once, so every
  route that calls the engine's tools records each call. A read, a tool whose declared effect is read-only, gets one
  record when it ends. An effect, any other call, gets its start written and flushed to the disk before it runs; a
  start that can't be written means the tool never runs. A call played back from a recording never runs, so its one
  record is its end, played back, naming the recording.
- **No sink, no tool.** An engine with no audit sink refuses every call, read or effect, and the model reads that the
  audit is unavailable, never that the tool failed. A sink that can't take a record stops a read before it runs as
  surely as an effect. A host built through `AgentHost` gets the default file sink unless its program names its own,
  and with neither a log folder nor a sink it stops at start, naming `Agent:LogDirectory`.
- **Unknown is not failed.** An effect that throws, times out or is cancelled is unknown, unless the tool threw
  `EffectNotAppliedException`, which a tool throws only before anything that could change the world. A tool
  whose effect was cut off but whose model must still read what it printed answers with its text and reports the
  outcome unknown with `EffectOutcome.ReportUnknown()`; the process runner reports it for every run it stops at its
  limit. A look-up a call makes on its way to the work, such as asking an interpreter its version, changes nothing and
  isn't the effect, so one cut off doesn't make the call unknown. A program that is the call's own work is never such a
  look-up. An effect's start with no end, because its process died or its end couldn't be written, is ended as unknown
  by the next start's recovery, and the record never retries it. When an effect's end can't be written, the model is
  told the outcome is unknown and not to repeat the call before checking; when a read's end can't be written, its
  result is withheld from the model, since the record doesn't hold it.
- **The record explains the operation, it doesn't copy it.** No result is kept. A call's line holds the tool, its
  effect and whether that effect was declared or assumed, the call's ids, the turn, the outcome, and each declared
  argument as a typed entry with its keyed hash and its length in bytes. An argument is kept readable only where
  its tool marks it `[ReadableInAudit]`, as a parameter or a draft record's field that names the operation's target
  in the agent's own world, such as a workspace-relative path or a branch: a flag as `true` or `false`, and text up
  to `Limits:Host:AuditReadableCharacters`, 256 at most, a cap a host may lower and never raise, unless it holds
  `://`, since a URL may carry credentials. A key the tool doesn't declare is counted and hashed, never named. In a
  visitor's turn every value is hashed, marked or not, and under the key made for the process, whatever key the
  host set, so no lasting key ever reaches a stranger's values; every host that takes a stranger's request sets the
  turn's visitor mark before the engine runs, and a visitor's ask of another agent stays a visitor's turn. A host
  whose key is off on purpose takes no stranger's mark: it names no one, and it doesn't start while a lasting hash
  key is set, so no lasting key ever reaches a value an unauthenticated caller sent. A readable value is what the model sent, captured before the tool
  checked it: it may be refused, it may hold a person's details, and it proves neither that the tool accepted it
  nor that anything ran. The hashes are pseudonymous, not anonymous: equal values under one key hash alike, so two
  visitors' equal values can be linked while their process runs, and so can a visitor's and an operator's when the
  host sets no key. `Agent:AuditHashKey` sets the operators' key, 32 to 64 random bytes in base64; the key is split
  so a line's key id is never the hash of a value, and it is never written or logged.
- **Every decision about a call is on the record before anything it allows runs.** A refusal is written when the
  call comes, a request for approval before a person is shown it, and a person's answer when it takes effect,
  before the model is asked; a decision that can't be written stops what it would allow. A request names a tool
  the turn may not have, since the tool loop puts every call of a round to the person once one needs approval, so
  its line keeps a made-up name readable only when it has a tool name's shape, letters, digits, `_` and `-` up to
  64, and otherwise its keyed hash in a field of its own, never in the name's place. An answer whose line can't be
  written stops its own turn and its call never runs; a later turn writes it after closing that call, keeping when
  the person answered, and while it still can't, the turn goes on with a warning, since the answer can allow
  nothing more.
- **Every line says who acted, for whom, under what, and why.** Every line says the agent that acted; the principal
  its host named, never inferred, and in a visitor's turn always a visitor; the authority, a named policy, no
  policy, an answer, or a remembered approval by its first request's id, or no gate; and the turn's cause when its
  host set one, never the session's id in its place. A shared key is a shared credential, never a person, and a
  remembered approval keeps its first authority. Every host names the principal from the caller it authenticated,
  around each turn and around each answer, and never from what the model, a request's body or a screen says. A
  console and the editor beside it, and a one-shot run from a script, name the person at this machine, by the
  operating-system account the host runs as. The API names the key it was given as a shared key, by the setting it
  is read from; a signed-in person by their account, `{tenant}/{user}`, and when a request brings both the key and
  the cookie the web's own call is accepted by, the account is named and the rights stay the key's (on a host with
  accounts, the rights are the person's, [ADR 0147](0147-one-account-many-tenants-the-host-names-the-product.md)); and
  the open door's caller as a visitor. A visitor's ask of another agent stays a visitor, and an operator's, an account's or
  an eval's ask arrives as the shared key it presented, its session's `parent` joining it to the asking turn. The
  MCP server names its key over HTTP and the person at this machine over stdio. A host's own run with no caller,
  such as the orchestrator's, names no one and says why in the turn's cause. A host whose key is off on purpose
  names no one. An approval names only the first call it lets run in a turn.
- **Every effect is known.** A tool method the engine describes is refused, when its function is made, unless it
  declares its effect with `[ToolEffect]`. A function the engine didn't describe, such as one a host's discovery
  hands in, keeps the worst case, and its line says the effect was assumed.
- **The record is kept where the agent's tools can't reach it.** A host doesn't start when its default file
  store's folder is its workspace or lies anywhere inside it, naming the folder's setting and
  `Agent:WorkspaceRoot`. The comparison is on full paths with every link and junction on the way resolved a folder
  at a time, names compared as the operating system compares them, a blank workspace refused, and any error while
  resolving stops the host and never lets it start. A program's own sink is never checked. A folder outside a
  host's workspace can still lie inside another host's, as a Claude Code worktree's development record lies inside
  its main clone's, and only that host's file tools refusing the folder keep it out of reach. Where the agent's
  children run as the person, as on Windows in development, a folder outside the workspace keeps the record from
  the file tools only: a Windows record is not tamper-resistant against an agent with workspace write access, and
  the verifier says it is not independent evidence, whatever environment the writer ran in. A database store is out
  of reach in its own way: its address and its user's secret come only from the host's environment, never reach a
  child the agent starts, and that user, the one the setup makes, may find and insert lines but never rewrite, delete
  or index them, and the start log names an address whose user may do more. A leaked address can still add and read
  lines and change any writer's lease and checkpoint: it can stop a live writer, hide a gone writer's open calls from
  recovery, or block appends with a bad document above the end, but it can't change or delete a line.
- **Every host proves it.** Each host's tests derive one public abstract contract, `HostAuditContract`, per route
  and caller, proving that a read and an effect leave their lines, and every line the principal that caller gets; a
  route whose caller can answer also proves an ask its `asked` line, an answer its line with the answerer's
  principal, and the approved call naming that answer. A gate test holds two named lists equal to the hosts under
  `src/hosts`, and the publish workflow runs the category before its first pack, so no package is released while a
  host misses a call.
- **One chain over the exact bytes.** Each line is an envelope, `{"v":1,"seq":n,"prev":"…","record":{…},"hash":"…"}`,
  hashed with SHA-256 over a fixed separator and the line's own bytes, never a re-serialised form, and read back by
  one strict reader. The envelope's `v` versions the chain; the record inside names its `kind` and its kind's
  `schema` first, and the strict reader refuses a kind, a schema, a field or a missing field it doesn't know. A
  record that can't be written as a line refuses its one call and never stops the record for the process.
  Recovery and the verifier read through that one reader: recovery stops the host on a record it can't read and
  leaves the folder as it was, and the verifier breaks the chain there with the reader's reason. The verifier
  names the first edit, removed line or reordering it finds, and every verdict says what it can't prove: that the
  end wasn't cut, how durable a line was beyond what its writer asserted, and anything about lines of an earlier
  format.
- **A format is a folder.** The default store keeps its files and locks in a folder inside the audit folder named
  for the format, `format-4` today. Any change to what a line may hold raises that name in the same commit, and a
  frozen contract of the format's kinds, which no update switch rewrites, fails a change that doesn't. So a deploy,
  a rollback or an old container on a shared volume each read their own format's files, and the older generation is
  retired, never read or migrated (ADR 0049). The audit folder stays the one place a person names and copies, and
  the verifier refuses one with no format folder, or an empty one, rather than calling it intact. A database store names its
  collections for the format the same way, so a raise is a person's work before the deploy: run the MongoDB setup
  for the new format first, or the new build's store refuses to start, naming the command.
- **Each writer states its claim.** Opening the record, in the store's one locked turn, reads the folder strictly
  first, then writes this writer's claim once per folder in its process: its OS family, the file system it read
  the folder as, and the three guarantee facts, with no path, host or user name. Then it ends the gone writers'
  starts as unknown. A claim records what the writer asserted at open, never proof that it held an exclusive or
  valid lock. A verdict gives each writer's claim for its lines after it; lines before a claim, or from a sink never
  opened, have none.
- **A store behind a seam.** The chain, the readiness and the rule that a failed write breaks the sink until its
  process starts again live once, over a store. The default store is monthly files in the folder
  `Agent:AuditDirectory` names, else an `audit/` folder of the log folder, kept from two writers by a gate per folder inside a process and an append lock between processes. A
  torn last line is kept as it is and the chain goes on in the month's next segment, which names the torn bytes.
  The other store is MongoDB or Azure DocumentDB, chosen by `Agent:AuditStore` where a host composes it: each line
  is a document whose `_id` is its place in the chain, so two writers can never hold one place, a writer that loses
  the race reads the new end and tries again, and an answer lost on the way is read back at the place tried rather
  than guessed. The writer is the process, and how it is told dead differs by store. The file store's writer holds
  the OS's lock while it lives, so recovery tells a dead writer from a live one by the lock the OS lets go, never
  by time. The database's writer holds a lease the database's own clock judges, renewed while it lives; one whose
  lease ended is revoked before its calls are ended as unknown, and a writer stops itself once half a lease has
  passed with no renewal. That promise is weaker than the lock's: a writer alive but paused past its lease can be
  declared gone, and a line it was already sending can still land after its unknown end, because nothing fences
  the insert. A database writer's claim says only that its lines were acknowledged.
- **What the disk guarantees is said, not assumed.** On Linux, when the audit folder is on a supported file system
  (ext2, ext3, ext4, xfs or btrfs), the store syncs each record and syncs the folder when it makes a new segment.
  This gives the full guarantee, provided the complete storage stack beneath the file system honours and
  propagates the flushes those syncs need to be durable. The guarantee is decided per audit folder, by the file
  system it is on, never by the OS alone.

  The framework reads the folder's file system type, not its backing device or how the storage stack behaves. So
  the full guarantee rests on the host's storage configuration. The framework can't establish that a network block
  device, a virtual disk, a controller or a physical device honours the flushes the kernel sends, nor that the
  mount's options keep the ordering it needs. A storage server that offers no flush, a virtualisation host that
  doesn't pass flushes on, or a file system set up with its ordering barriers off is outside what the full
  guarantee can claim. The full guarantee is therefore conditional on the storage stack honouring the sync
  contract, never independent proof that the data reached non-volatile media. A deployment that can't trust that
  stack must not rely on it.

  Anywhere else, Windows, a network share such as SMB or NFS, a virtual machine's shared folder, an overlay or
  memory, the sink reports three facts: the data was acknowledged, reaching persistent media is not established,
  and a new file's name being durable is not established. The host logs these facts at start. Windows is never
  reported as giving Linux's power-loss guarantee, and its guarantee is never called "content flushed". The
  default file store needs the OS's file lock, which .NET doesn't give on macOS, so a host there names a sink of
  its own.

  The verifier can't establish which guarantee applied when existing lines were written, because a folder may have
  been copied or moved. A writer's claim keeps what it asserted at open, and that assertion is all the record holds:
  every verdict says that historical durability is unproved beyond it. The current folder's file system must not be
  treated as evidence of the conditions under which its records were written.
- **The store is mounted apart from the agent's reach.** Where a host runs in a container, the audit store is
  mounted independently of every path the agent's shell and file tools can modify: a volume of its own, root's,
  beneath no folder they can write, and the program's settings name it as `Agent:AuditDirectory`. Its name doesn't
  matter; its independence does. A store mounted inside a folder they can write isn't independent, since a rename
  there can lay a link where the mount goes, and the container runtime follows it on the next start. A compose test
  holds each service's own mounts to it. As further protection, not the boundary, the default file store refuses a
  folder with a link or a reparse point anywhere on the way to it before it makes or opens anything, naming the
  link.
- **A record is not an approval.** The MCP server publishes the registry's tools without the tool loop's guards or
  the approval gate, so its calls are recorded, not approved. No part of the framework claims an approval because a
  call was logged.

## Which child builds each part

| Part | Child |
|---|---|
| The record and its format version, the sink and its store seam, the default file, the chain and its verifier, the writer's lock and recovery to unknown, the wrapper every route passes, `EffectNotAppliedException`, no sink no call, every host given the file, the audit folder's own setting and every container's separate mount | F42.3.1 The record |
| Each line's kind and schema and its format's folder, every effect declared, the hash key, the arguments readable or hashed, the writer's claim | F42.3.2 What a record says |
| Each pack's `[ReadableInAudit]` marks, the golden of every readable field, Build a pack's checklist | F42.3.6 The packs' readable fields |
| Refusals, asks and answers where they happen, remembered approvals, the agent, principal and authority, the cause | F42.3.5 Who allowed it and why |
| Who decided, from each host's authenticated caller; the audit folder's override; one coverage test over every host and route, the release gate | F42.3.3 Every host writes it (built) |
| A MongoDB store behind the same seam, picked by a host's setting | F42.3.4 MongoDB audit store (built) |
| The verifier reads a collection: AuditCheck walks a MongoDB record's chain as it walks a folder | F42.3.7 The verifier reads a collection |

## Consequences

Every host now needs a place to write the record, so a program with no log folder and no sink of its own doesn't
start, and its message names the setting. Every engine a test builds by hand names a sink, the shared in-memory one.
The audit is timed by the system clock, never an agent's own, since a free replay's clock is the recording's.

An effect costs one flushed write before it runs and one after, and every call waits for a gate a folder's writers
share, bounded by `Limits:Host:AuditLockTimeout`. A failed write stops every tool of the process until it starts
again, which is the price of never writing past a line the disk may not hold.

The chain proves less than it looks. It finds an edit, a removed line or a reordering, but a cut end, or a file
written again from the start, needs a checkpoint outside the writer. F194's recovery checkpoint records where to
resume scanning and its retention anchor links the kept months to the prior hash. Neither establishes that external
proof. A read whose
process dies before its record is written leaves no trace, and a Windows file's first seconds after it is made are
not proved to survive a power cut. The docs say each of these.

The record is of the engine's tools, so what the MCP server serves of its own is outside it. Its one tool of its own,
`GetSkillDocumentation`, hands an outside client the engine's built-in system prompt from memory, with no arguments
and no effect, and no agent's model calls it; the packs' feeds it serves as resources are reads, not tool calls.
Neither is recorded, and a test of the MCP server's lists fails the day a second tool of its own appears.

## Links

- [ADR 0004: arguments as data](0004-arguments-as-data.md), [ADR 0005: guard the context](0005-guard-the-context.md)
- [ADR 0028: packs stay convertible to MCP](0028-packs-stay-convertible-to-mcp.md), why the MCP server publishes the
  registry's tools
- [ADR 0049: nothing is backward compatible before a sale](0049-nothing-is-compatible-before-a-sale.md), why the
  strict reader refuses any other shape
- OWASP, [Logging Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Logging_Cheat_Sheet.html); NIST SP
  800-53 [AU-9](https://csf.tools/reference/nist-sp-800-53/r5/au/au-9/); Crosby and Wallach,
  [tamper-evident logging](https://www.usenix.org/legacy/event/sec09/tech/full_papers/crosby.pdf); Jepsen's
  [`:info`](https://raw.githubusercontent.com/jepsen-io/jepsen/main/doc/tutorial/03-client.md), an unclear result
  may have happened; read 2026-12-07
- F42.3 in the [work log](../work-log.md); `src/engine/LouisAgent.Core/Audit/`,
  `src/engine/LouisAgent.Core/Agent/Audit/`, `src/engine/LouisAgent.Core/Hosting/Audit/`

---
[Docs index](../README.md) · Related: [Architecture](../architecture/README.md) · [ADRs](README.md)
