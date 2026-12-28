# The general packs

> **Design doc.** The tools any agent may want, one pack each: what each holds and what it gets from the engine.
> **Elsewhere:** why they aren't in core in [ADR 0076](../../../src/docs/adr/0076-core-ships-no-agent.md), how to write one in
> [Build a pack](../../../src/docs/guides/build-a-pack.md).
> **Kind:** library (`net11.0`, one a pack)
> · **Paths:** `packs/tools/LouisAgent.Packs.Files/`, `.git`, `.dotnet`, `.shell` and `.web`
> **Also shows:** `composite-structure`, `component`

![The general packs: files, git, .NET, shell and web](diagrams/general-packs.svg)

| Pack | Toolsets | Holds | Needs from the engine |
|---|---|---|---|
| `LouisAgent.Packs.Files` | `files` | Read, write, search, copy, rename and delete in the workspace; PDF, Word and Excel as text | The workspace root |
| `LouisAgent.Packs.Git` | `git` | Status, diffs, branches, commits, merges, history; one runner shared by five classes | The workspace root |
| `LouisAgent.Packs.DotNet` | `dotnet` | Build, test, run, restore, list packages | The workspace root |
| `LouisAgent.Packs.Shell` | `python`, `powershell`, `bash` | The tools the model calls, on the script runners of `LouisAgent.Abstractions` | The workspace root |
| `LouisAgent.Packs.Web` | `web` | Search, fetch, read a drawn page, check a quote, convert money | Search, a guarded fetcher, the renderer, the rates |

Each says `ComesBeforeTheEngine`, so a session's tools keep their order: these, then the engine's, then a product's.

**The files pack's search says where text is, briefly.** `SearchWorkspace` returns each hit as `path:line: text`,
from the folder it's given (`searchPath`, the whole workspace by default), so an agent can search only the repository
it was handed. A hit's line comes back whole up to 200 characters, as every line of ordinary code does; a longer one,
such as a recording's one-line JSON, shows the part around the match, marked as cut with its full length, and
`ReadWorkspaceFile` reads the file whole. So a search's answer stays small enough that the engine never has to
summarise it.

**Both searches walk the tree the same way, and stay inside the workspace.** `SearchWorkspace` and `FindFiles` take
their files from one walk, `WorkspaceWalk` in `LouisAgent.Abstractions`, which looks at each entry before it goes
into it. It never goes through a symbolic link or a Windows junction, so a link to a folder outside the workspace
shows nothing from there, and a link back up the tree can't send the walk round in a loop. A folder it found is
asked again just before the walk opens it, so one swapped for a link while it waited its turn isn't walked through
either, and `SearchWorkspace` reads each file through the walk's `ReadLines`, which asks the same of the file, and of
every folder between it and the workspace, as it opens it. A swap can still land between that check and the opening, so the window is shorter, not closed;
a no-follow open would close it, and FX399 plans one. It also
never goes into the folders the tools skip: `.git`, `.idea`, `.vs`, `bin`, `obj` and `node_modules`. A folder named
`packages` is walked like any other, because source lives in one in a monorepo, and this repository keeps three
projects under `src/tests/packages/`; NuGet's own packages sit outside the workspace in `~/.nuget/packages`, and an old
solution's `packages` folder is one git usually ignores, so both searches below leave it out. `FindFiles` then
matches each file's name against the pattern, `*` for any characters and `?` for one, with case ignored on every
system, and lists at most 500. A text search stops as soon as it has the lines it was asked for.

**Inside a git repository, both searches read only what git would show.** That is the tracked files and new ones,
never what the repository's `.gitignore` leaves out, such as logs, build output, local data and other checkouts kept
inside it, the way ripgrep, fd, `git grep` and Claude Code's own Grep behave. Without it, a search of a repository
counts whatever piled up beside the code: the most lines a text search returns, 100, can fill up before a real file
is reached, and a find by name, sorted by path and cut at 500, can list only copies under an ignored folder whose
name sorts first, such as `.claude/worktrees/`. The search asks git
with `git ls-files --cached --others --exclude-standard`, run in the folder being searched as the scripts' account,
and walks the tree as before, skipping each file git didn't list. Git runs as a read, with the same switches the git
pack's reads use (`GitReads` in `LouisAgent.Abstractions`): no file monitor the repository's configuration names, and
no optional lock, so the index is never written. `RepositoryFiles` in the pack's `Listing/` folder does this. It asks
git only when a `.git` sits in the searched folder or above it, no higher than the workspace's root, so a folder that
isn't a repository, or one where git doesn't answer within ten seconds, is searched whole as before. The model can
ask for the ignored files too, with `includeIgnored`, on either search. The walk still goes into an ignored folder
before it skips each file in it, so a large one still costs time.

**The web pack holds only tools.** The browser, the search providers and the guards around every fetch stay in the engine,
so a pack can't reach an internal address or skip a site's `robots.txt`. It keeps its own small PDF reader, because a pack
references no other pack.

**What a page says reaches the model inside a frame.** `FetchUrl` and `ReadRenderedPage` hand back a page as outside
text of the kind *web page*, named for the tool that read it: an opening line with a boundary, then the page's address
(written whole and still escaped) and its title, then the part of its text asked for, then a closing line with the same
boundary. Everything the page wrote, its title too, sits inside, and a closing line the page writes itself can't end the
frame, so the line that says how to read on, by calling the tool again with a `startIndex`, comes after the frame and
is ours. `WebSearch` frames its results the same way, as *search results*, with the query in the heading inside. How
the frame is built is in [the abstractions' design](../../../src/docs/projects/LouisAgent.Abstractions.md#4-the-shared-rules).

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

The git pack's tools all start git, and git runs the repository's hooks: a commit runs `pre-commit` and
`commit-msg`, a checkout or a switch `post-checkout`, a merge or a pull `post-merge`, anything that moves a branch or
a tag `reference-transaction`, and anything that writes the index `post-index-change` (git's own `githooks` page). A
hook is code the workspace holds, which the model could have written, so it can do anything, the network included. So
every git tool that writes is declared destructive, open-world and not idempotent: the staging, the commits, the
branches, tags and stashes, the merge, rebase and cherry-pick, the discards and the hard reset, the config and remote
it sets, and `Push`, `Pull` and `Fetch`, which reach a remote besides. The reads, the status, the diffs, the log, a
commit, blame, a file's history, the branches, tags, stashes and remotes listed, and a config value, run nothing the
repository names. Git would: its configuration can name a filesystem monitor, an external diff and a signature
program, and its attributes can send a file through a filter or diff driver whose programs the configuration names,
and a plain `git status` or `git diff` runs some of them. So every read goes through `GitRunner.Read`. It runs git
with no optional lock (a status never rewrites the index, so no `post-index-change`), with `core.fsmonitor` and
`log.showSignature` off, and with every driver program blanked. Attributes come from four places,
`.git/info/attributes`, a `.gitattributes`, the file `core.attributesFile` names and the system's, but an attribute
only names a driver: the program always comes from configuration, under exactly five key families, `filter.*.clean`,
`filter.*.smudge`, `filter.*.process`, `diff.*.textconv` and `diff.*.command` (`GitSettings.ProgramKeys`, in
`LouisAgent.Abstractions`, which the API's own git reads ask too).
Before each read, git lists every one of them that is set, and each is passed empty through `--config-env`, which git
splits at its last `=`, so a driver whose name holds one has nothing to run either, whatever source names it, while
the repository's other attributes, its line endings among them, still apply. A merge driver runs only on a write, so
it stays out. When git can't list its configuration the read doesn't run and says so. The reads shaped like a diff
add `--no-ext-diff --no-textconv`, and they and the status add `--ignore-submodules=dirty`, with `diff.submodule`
held at `short`: a submodule keeps its own configuration, which the list never sees, so a read never looks inside its
files, and a submodule that moved still shows by its commits. So the reads are read-only, idempotent and
closed-world, a new read goes through `Read` and never `Run`, and `GitReadsRunNoCodeTests` plants all five families
in each of four attribute sources, one of them named with an `=`, with the monitor, the external diff and a
submodule's own drivers, on real git, and holds that each read gives its usual answer and runs none of them.

The git reads leave a secret file's content alone too, as the file tools do. A diff or a blame of one by name is
refused. A diff that takes one in, a whole workspace's or a folder's, lists it and says its changes aren't shown
(`SecretDiffs`, in `LouisAgent.Abstractions`). The reads shaped like a diff pass `--no-color`, `--src-prefix=a/` and
`--dst-prefix=b/`. A diff goes through `GitRunner.ReadPatch`, which filters git's output before anything else is done to
it. An answer is cut at 12,000 characters, with a line that says how much was left out, and a diff that failed gives
git's exit code and reason (`GitAnswer`).

Some settings of git's name a file git reads for itself. So before every command, a write too, git lists those settings,
and while one names a secret file the tools run no git and say which setting it is (`GitSettings`, in
`LouisAgent.Abstractions`). A setting that names an ordinary file works as always.

`ShowCommit` shows a commit and the names of its files. It takes a commit, a branch or a tag; a search by message is
written `HEAD^{/text}`.

The .NET and shell packs start processes, and a process can do more than its description says: a build or a test runs
the project's own code, a restore reaches package feeds, and a script can do anything its interpreter can. So every
tool of theirs that starts a process is declared destructive, open-world and not idempotent, whatever command it
means to run. That holds for the info probes too, `DotNetSdkInfo`, `BashInfo`, `PowerShellInfo` and `PythonInfo`,
though each runs only a fixed command. The one exception is `DotNetListProjects`, which starts no process and only
lists the workspace's files, so it is read-only, idempotent and closed-world. It walks the workspace with the same
`WorkspaceWalk` the files pack's searches use, which never goes through a link, so a link inside the workspace can't
make it list projects outside. It skips only the build output its description names, `bin`, `obj`, `node_modules`
and `.git`, and lists a project in a folder named `packages`, since source can live there.

A script or a project they are given by its path is found the way the files pack finds a file, through
`WorkspaceBoundary`: the path is relative to the workspace, never above it and never through a symbolic link, and a
path that breaks one of those is refused with the boundary's own words before any process starts.

**Each pack says what the audit record may keep readable of a call.** Every call's line keeps each argument as a
keyed hash, which matches equal values without showing them, and a tool keeps a field as it was sent only where it
marks the parameter `[ReadableInAudit]`. These packs mark the fields that name what a call worked on in the
workspace, and the flags that say how it ran. Everything else stays hashed: what was written or looked for, a
message, a config value, a URL, and every number, which the engine won't let a pack mark at all. A value holding
`://` is hashed whole even where it is marked, and a visitor's turn keeps nothing readable. What to mark and why is
in [Build a pack](../../../src/docs/guides/build-a-pack.md#say-what-the-audit-may-keep-readable).

The files pack keeps every path readable: the file a read, a write, an append or a delete touched, the folder a
listing or a search started from (`searchPath`), both ends of a copy and of a rename, and whether a search took in
what git ignores (`includeIgnored`). It hashes what was written (`content`), a search's words and its name pattern,
a table's `sheet`, which is part of the file's contents, and the counts and offsets.

The git pack keeps the refs and paths that say what moved where: the branch made, switched to or deleted, the branch
or commit merged in, the one rebased onto, the commit picked or shown, the tag, the stash, the target of a hard reset, the paths
staged, unstaged, discarded or diffed, the file blamed or followed, and the remote and branch of a push, a pull or a
fetch. So are its flags: `all` on a list of branches, `force` on a delete or a push, `abort` on a rebase, `pop` on a
stash applied and `noEdit` on an amend. It hashes every message, a commit's, a merge's, a tag's or a stash's, the
config's `key` and `value`, since a value may be a person's name or mail, a remote's `url`, which may carry a token,
and a search's text, author and dates. A remote's name is kept on `AddRemote`, `GetRemoteUrl`, `Push`, `Pull` and
`Fetch`. A remote given as an address without `://` (git's scp-like `user@host:path`, a remote helper's
`transport::address`, or a local path) is kept readable as the model sent it, up to the cap; only a value holding
`://` is hashed.

The .NET pack keeps the project, its configuration, the package added or removed with its version, and the flags
`noBuild` on a test and `includeWarnings` on a build. A test filter, a program's arguments and its standard input are
free text, so they stay hashed, with the time limit. The shell pack keeps a script's path on `BashRun`,
`PowerShellRun` and `PythonRun`, and whether a bash script ran `strict`. Inline code, its arguments and input, and
the packages `PythonInstallPackages` is given stay hashed, since a pip specifier may be an address or carry an
index's credentials. The web pack keeps the two currency codes of `ConvertCurrency` and the `freshness` of a search,
which are closed choices once the tool checks them. A search's words, the `site` it was narrowed to, which the
search sends as part of its words, a page's address, a quote and a product stay hashed, as do the amounts and
counts.

`ReadableFieldsTests`, in `packs/tests/LouisAgent.Packs.Rules.Tests/Audit/`, holds every one of these marks to a
file that lists them, edited by hand, and `PackArgumentsTests` beside it reads real calls of each pack's tools as the
audit does, never running one, and checks what is kept and what is hashed.

## What a stop ends

When a person stops the turn, or a client lets go of its call, a tool gets a cancelled token. The tools that can run for
minutes pass it on to the program they started, and it ends within seconds, with the programs it started:
`BashRun`, `PowerShellRun`, `PythonRun` and `PythonInstallPackages`, and `DotNetBuild`, `DotNetRestore`, `DotNetClean`,
`DotNetTest`, `DotNetRun` and `DotNetListPackages`. A skill's script stops the same way, and a draft whose script was
stopped isn't kept. What such a call did before the stop is unknown, and the audit record
says so. It says the same of a call that ran into its time limit, though the model still reads what the program
printed.

A program stays in its script's group even when the one that started it has ended, so a stop finds it: on Windows the
group is a job, elsewhere a session, which every run gets for its own. Outside Windows a program can leave by opening a
session itself, as `setsid` does. When such a program still holds the script's output at the time limit, the answer says
that it may still be running. When it closed its output, nothing shows it. The same warning goes to the
host's log, for a stopped call too, which has no answer to carry it. Work a script hands to a build server that an
earlier run left behind isn't stopped either, since that server isn't the script's. A script outside Windows has no terminal, so
it can't ask at the host's keyboard.

The git tools finish the command they are in, at most 30 seconds each, and `DotNetAddPackage` and `DotNetRemovePackage`
finish their edit. Git killed half way can leave `.git/index.lock` behind, and then no git command works until a person
deletes it. Making Python's virtual environment finishes too, since a half-made one would be taken for a ready one.

A Python install does stop, since it may run for five minutes. It can leave the package it was on half installed, as an
install past its time limit can. Installing the same package again normally repairs it. After a stopped upgrade, pip may
go on warning about a leftover folder whose name starts with `~`.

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

The workspace and its git belong to the host itself, not to a customer. So both packs' views first ask the web's
`IAccountAccess` whether this person may see them. Until that's a yes they draw nothing and read nothing, and on a site
without accounts it's always a yes. The API refuses the same calls by itself.

**Tests** are in `packs/tests/`, one project per pack, and a `.integration-tests` project where a tool starts a process.
`APackInstallsAsAPackageTests` proves a pack runs from a NuGet package with no engine in its dependencies.

---
[Packs' docs](../README.md) · Related: [Build a pack](../../../src/docs/guides/build-a-pack.md)
