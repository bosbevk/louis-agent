# The general packs

> **Design doc.** The tools any agent may want, one pack each: what each holds and what it gets from the engine.
> **Elsewhere:** why they aren't in core in [ADR 0076](../../../src/docs/adr/0076-core-ships-no-agent.md), how to write one in
> [Build a pack](../../../src/docs/guides/build-a-pack.md).
> **Kind:** library (`net10.0`, one a pack)
> · **Paths:** `packs/tools/LouisAgent.Packs.Files/`, `.git`, `.dotnet`, `.shell` and `.web`
> **Also shows:** `composite-structure`, `component`

![The general packs: files, git, .NET, shell and web](diagrams/general-packs.svg)

| Pack | Toolsets | Holds | Needs from the engine |
|---|---|---|---|
| `LouisAgent.Packs.Files` | `files` | Read, write, search, copy, rename and delete in the workspace; PDF, Word and Excel as text | The workspace root |
| `LouisAgent.Packs.Git` | `git` | Status, diffs, branches, commits, merges, history; one runner shared by five classes | The workspace root |
| `LouisAgent.Packs.DotNet` | `dotnet` | Build, test, run, restore, list packages | The workspace root |
| `LouisAgent.Packs.Shell` | `python`, `powershell`, `bash` | The tools the model calls, on the composition's script runners | The workspace root |
| `LouisAgent.Packs.Web` | `web` | Search, fetch, read a drawn page, check a quote, convert money | Search, a guarded fetcher, the renderer, the rates |

Each says `ComesBeforeTheEngine`, so a session's tools keep their order: these, then the engine's, then a product's.

**The files pack's search says where text is, briefly.** `SearchWorkspace` returns each hit as `path:line: text`,
from the folder it's given (`searchPath`, the whole workspace by default), so an agent can search only the repository
it was handed. A hit's line comes back whole up to 200 characters, as every line of ordinary code does; a longer one,
such as a recording's one-line JSON, shows the part around the match, marked as cut with its full length, and
`ReadWorkspaceFile` reads the file whole. So a search's answer stays small enough that the engine never has to
summarise it.

**The web pack holds only tools.** The browser, the search providers and the guards around every fetch stay in the engine,
so a pack can't reach an internal address or skip a site's `robots.txt`. It keeps its own small PDF reader, because a pack
references no other pack.

**Each tool declares what it does to the world**, MCP's four hints in a `[ToolEffect]` on its method, so the
approval policy and the MCP server read the same thing ([Build a pack](../../../src/docs/guides/build-a-pack.md)). The
web pack only reads. `WebSearch`, `FetchUrl`, `ReadRenderedPage` and `VerifyQuote` fetch pages from the internet and
change nothing there, so each is read-only, idempotent and open-world. `ConvertCurrency` works out a sum from the rates
the host already loaded, so it is read-only and reaches nothing outside the machine.

The files pack works in the workspace on this machine, so every tool is closed-world. Its reads, `ReadWorkspaceFile`,
the listings, `SearchWorkspace`, `FindFiles` and the documents' `ReadDocument` and `ReadTable`, are read-only and
idempotent. `WriteWorkspaceFile` replaces a whole file, so it is destructive; writing the same content twice leaves the
same file, so it is idempotent. `DeleteFile` and `DeleteDirectory` are destructive, and a second call leaves the same
state. `AppendToFile` adds and destroys nothing, but each call adds again, so it is not idempotent. `CreateDirectory`
does nothing to a folder that is already there, and `RenameFileOrDirectory` and `CopyFile` refuse when the target
exists, so they overwrite nothing: none of the three is destructive, and a repeat leaves the same state.

The git pack works on the repository on this machine, except for three tools. `Push`, `Pull` and `Fetch` reach a
remote, so they are open-world; a push may force with `--force-with-lease`, so it is destructive too. The reads, the
status, the diffs, the log, a commit, blame, a file's history, the branches, tags, stashes and remotes listed, and a
config value, are read-only and idempotent. What throws work away or rewrites history is destructive: `ResetHard`,
`DiscardUnstaged`, `AmendCommit`, `Rebase`, `DeleteBranch` (which may force with `-D`), `DeleteTag`, `ApplyStash`
(which may pop the stash it applies) and `SetConfig`, which overwrites `user.name` or `user.email`. What only adds,
a commit, a branch, a tag, a merge, a cherry-pick, a stash, staging, a new remote, is not destructive; a commit, a
merge, a cherry-pick and a stash are not idempotent, since a second call adds again.

The .NET and shell packs start processes, and a process can do more than its description says: a build or a test runs
the project's own code, a restore reaches package feeds, and a script can do anything its interpreter can. So every
tool of theirs that starts a process is declared destructive, open-world and not idempotent, whatever command it
means to run. That holds for the info probes too, `DotNetSdkInfo`, `BashInfo`, `PowerShellInfo` and `PythonInfo`,
though each runs only a fixed command. The one exception is `DotNetListProjects`, which starts no process and only
lists the workspace's files, so it is read-only, idempotent and closed-world.

## How it works

A toolset opened, then a call, step by step.

![A toolset opened and a call: listed with what it lacks, or its tools built, and every call run behind the engine's guards](diagrams/general-packs-flow.svg)

![The general packs: from a catalogue to their tools and what they reach](diagrams/general-packs-diagrams.svg)

![A session and a tool call: the factory finds each toolset and builds its tools, and the guards run a call the model makes](diagrams/general-packs-diagrams-2.svg)

![The types: every pack the same shape, its toolsets building their tool classes from what the engine hands them](diagrams/general-packs-interface.svg)

Two of the packs bring screens of their own to the admin. The files pack's is the workspace's tree beside the open file:

![The files view holds the workspace's tree beside the open file, reads them from the API and hands a question to the chat](diagrams/LouisAgent.Packs.Files.Web-components-files.svg)

The git pack's is what changed, beside the diff that's open:

![The changes view holds the staged and unstaged groups beside the open diff, and hands a review to the chat](diagrams/LouisAgent.Packs.Git.Web-components-changes.svg)

**Tests** are in `packs/tests/`, one project per pack, and a `.integration-tests` project where a tool starts a process.
`APackInstallsAsAPackageTests` proves a pack runs from a NuGet package with no engine in its dependencies.

---
[Packs' docs](../README.md) · Related: [Build a pack](../../../src/docs/guides/build-a-pack.md)
