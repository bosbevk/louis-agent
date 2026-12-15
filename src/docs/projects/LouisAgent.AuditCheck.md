# LouisAgent.AuditCheck — design

> **Kind:** console tool (a console app) · **Path:** `src/tools/LouisAgent.AuditCheck/` · **References:** LouisAgent.Core ·
> **Docker service:** none · **Packed:** no

![The audit check: one audit folder in, the verdict in words and an exit code out](diagrams/LouisAgent.AuditCheck.svg)

## Purpose

Every host writes an audit record of what its agent's tools did, one chained line after another, and core can read that
record back and say whether the chain still holds, as a library call. This tool is the way a person asks:
give it the audit folder, or a copy of it, and it says in plain words whether the record is one unbroken chain, which
writers wrote it and what each claimed, and what no check of a record like this can ever tell you.

It exists so that someone who is handed a record, an auditor or you a year later, can check it without writing a
program. It is run by hand, on a folder, and never inside the process of a host that writes one.

## How it works

You give it one argument, the folder that holds `format-4/`, or a copy of that folder. It hands the folder to core's
`AuditVerifier.Verify`, the one reader of the record, and turns the verdict that comes back into lines of words. The tool
has no parser of its own: whatever core reads as a line is a line here, so the two can never disagree about what the
record says.

![A check: one argument, core's verifier, the words, and the exit code](diagrams/LouisAgent.AuditCheck-flow.svg)

The verdict is printed on standard output, and nothing else is. First it says whether the chain is intact, and how many
whole lines hold. If it breaks, it names the file and the line where it first breaks, the sequence that line was due to
carry, and what is wrong with it in words: the line was changed or cut, a line is missing or out of order, a line was
written again, a torn piece of a line isn't named, or the record inside a sound line isn't one this build reads. Where
the reader has a reason of its own, it is printed too. A record whose older months were retired says that the chain is
read from the first month still kept, and a last line cut off by a write that never finished is said to be torn, with
where, and does not break the chain, since a cut-off write leaves exactly that.

Then it lists the writers. Each writer is one process that opened the folder, and each states a claim when it does: the
operating system it ran on, its store, the file system it read the folder as, and three things it asserts about a
flushed write. The tool prints each writer with how many lines it wrote under its claim, and lines a writer wrote before
it stated any claim say so. A claim is only what the writer asserted, never something the check proved. A writer whose
store is a database is said to have kept its record there, with no more claimed than that the database acknowledged its
lines.

For each writer whose claim says Windows and whose store is files, it says that this writer's record is not independent
evidence, whatever machine or environment the check itself is run on. The reason is in the claim: it names the operating
system and can't say whether the run was a development one, and on Windows in development an agent's own shell and
builds run as the person and can reach a folder outside the workspace. So every Windows writer of files is said so, and
no Linux one is. A writer that kept its record in a database isn't, since its lines aren't on that machine's disk.

Last, every verdict says what it can't prove, the same four things however whole the chain is: that the tail is all there,
since lines cut off the end or a newer month's file gone whole leave a chain that still holds; how durable a line was when
written, which is only what its writer asserted; anything in an earlier format, which is not examined; and, when older
months were retired, anything before the retained start.

The exit code is the short form of all this. It is 0 when the chain holds, 1 when it breaks, and 2 when the folder can't be
read as a record at all: no argument or more than one, no `format-4/` folder, a folder with no segment in it, a folder that
is a link or lies under one, or a file that can't be read. In that last case it prints "Can't check this folder" and core's
own words for why, and never calls the folder intact.

## Running it

```bash
dotnet run --project src/tools/LouisAgent.AuditCheck -- <audit folder>
```

The tool only reads the folder it is given and writes nothing to it, so a copy is as good as the original, and a copy is
the safer thing to hand around.

![The types: a program, a command, a report and its message enum, over core's verifier and its verdict](diagrams/LouisAgent.AuditCheck-interface.svg)

## Structure

| File | What's in it |
|---|---|
| `Program.cs` | Passes the arguments and the console to the command |
| `AuditCheckCommand.cs` | The one command: checks the folder, prints the verdict, gives the exit code |
| `AuditReport.cs` | Turns a verdict into lines of words, and each thing a verdict can't prove into its words |
| `Messages/AuditCheckText.cs` | Everything it prints, as message templates |
| `Messages/AuditCheckLineText.cs` | The words for each reason a line doesn't read, such as a hash that isn't its bytes' |
| `Messages/Holes/` | The records that fill each template's holes, one folder for the chain and one for the writers |
| `LouisAgent.AuditCheck.csproj` | References core; not packed |

## Configuration

None. It reads no settings, no environment and no key: the folder is its one argument.

## Tests

`src/tests/tools/LouisAgent.AuditCheck.Tests` makes audit folders the way a writer leaves them, line by line, and runs the
command on each. An intact folder prints its lines and writers and exits 0; a folder with one line edited exits 1 and names
the line; a folder with no `format-4/`, and a call with no folder or two, exit 2 and say why; every verdict on a chain
prints what it can't prove, and each thing a verdict can't prove has words; a writer that claimed Windows is said not to be
independent evidence while one that claimed Linux is not; and a torn end is said but does not break the chain.
The verifier itself is tested in core, in `AuditVerifierTests` and its neighbours.

## Limits and plans

It checks that the record on the disk is one chain, and nothing more: what it can't prove it says in every verdict, and
the Windows note says why a development writer's record is no independent evidence. It has no way to compare a folder with
the host's own copy, and no option for another folder's format than the newest.

## Related docs

[LouisAgent.Core](LouisAgent.Core.md), where the record and its verifier are · [Debug and logs](../guides/debug-and-logs.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Guides](../guides/README.md)
