# FX343 to FX347: what the merge review of #677 found

![FX343 to FX347: the door lets compose read only its own files and runs only the options it knows, the scan sees links, unreadable folders and tracked secrets, a build waits while a secret lies in the clone, and two checks that failed open fail shut](diagrams/FX343-347-door-holes-overview.svg)

> **Plan for a bundle of five fixes, one branch and one pull request, approved by Louis on 2026-12-04 ("go").** Each fix
> keeps its own id, rows and tests. **Branch:** `fix/FX343-347-door-holes`, off `main` at `12297261f`, the merge of
> #677.

## Context

**Where they came from.** After #677 merged (FX339 to FX342: both stacks' secrets out of every repository, behind
one `up.ps1` per stack), Louis brought a review of the merge, 7.9/10. It found five ways round the new boundary.
Each was checked in the code on `main` the same day:

| Id | What is wrong | Where |
|---|---|---|
| FX343 | The door pins its compose file and `.env`, then hands compose every argument as given, so `up.ps1 -f override.yml up -d` merges a second file that can add a bind mount of any host folder; `--env-file` and `--project-directory` get through the same way. `Find-ComposeCommand` knows these options take a value, but only skips them. Compose's own help adds three more doors to a host file: `run -v` (a bind mount), `run --env-from-file` (a host file read into the container's environment) and `docker compose cp` (a host file copied in) | `demos/louis-agent/docker/up.ps1:47`, `src/site/docker/up.ps1`, `StackSecrets.psm1`'s `Find-ComposeCommand` |
| FX344 | The scan skips every link and junction, so a `.env` link to another repository's secrets, or a folder link over a folder of them, is never seen; a folder it can't read is skipped without a word, so the scan can be incomplete and still let a start through; and any file git holds passes, so a tracked `.env`, `.key` or `secrets.env` with a real secret in it passes too | `StackSecrets.psm1`, `Find-StraySecret` (the `ReparsePoint` skip, the `UnauthorizedAccessException` catch, `Test-Tracked`) |
| FX345 | The scan ignores case, and Docker's `.dockerignore` matching doesn't, so a `.ENV` or `server.KEY` in this clone is named by the door and still sent into the build, which the door lets run while a file is found | `StackSecrets.psm1`'s `-match`, the root `.dockerignore`, the door's `$WhileFound` |
| FX346 | The mount check reads "`docker ps` failed" and "Docker isn't there" as "nothing is running", so `settings.ps1` writes the secrets file when it can't know who mounts the folder | `StackSecrets.psm1`, `Get-MountedFolder` |
| FX347 | The orchestrator looks for links in `/state` with a recursive enumeration that includes reparse points, which may go into a folder link before the filter sees it, and loop on one that points back up | `StateFolderGuard.CheckNoLinks` |

**What was looked up.** Compose merges every `-f` file it is given, a later one adding services and mounts, and
`--project-directory` moves where relative paths resolve ([merge](https://docs.docker.com/compose/how-tos/multiple-compose-files/merge/)).
Compose v5.3.1's own help on this PC lists `run`'s `-v, --volume` ("Bind mount a volume") and
`--env-from-file`, and `cp` ("Copy files/folders between a service container and the local filesystem"); its
options are Go's pflag, which also reads `-fX`, `-f=X` and `--file=X`. Docker's `.dockerignore` matching compares
names exactly, so it is case-sensitive: that is the reading of
[moby/patternmatcher's source](https://pkg.go.dev/github.com/moby/patternmatcher), and the
[@balena/dockerignore README](https://www.npmjs.com/package/@balena/dockerignore), a port built to match Docker,
says its own default needs `ignorecase: false` to do the same. Microsoft's
[`EnumerationOptions`](https://learn.microsoft.com/dotnet/api/system.io.enumerationoptions) warns that a recursive
search can loop through a link, and [dotnet/runtime#52666](https://github.com/dotnet/runtime/issues/52666) and
[#97123](https://github.com/dotnet/runtime/issues/97123) show recursion and links on Windows and Unix, the fix
suggested there being a walk that decides itself whether to go in. What could not be confirmed: whether .NET 11's
recursion on Linux goes into a folder link when `AttributesToSkip` is 0. FX347's walk makes that moot, and its
test is the proof.

**Louis's picks, 2026-12-04, on cards.**

- **Tracked files:** a secret-named file passes for being tracked only when it is a template (`.example`,
  `.sample`); any other tracked one is named and stops a start. Today this repository tracks only the two
  `.env.example` files.
- **The build and case:** while a found file lies inside this clone, which is every image's build context, `build`
  is refused too. A file found in another repository under `REPOSITORIES_PATH` never reaches a build, so `build`
  still runs for those. No case list is kept.
- **The plan:** written, and shown before step 1.

## Design

**The door's arguments (FX343).** The door already owns the compose file, the `.env` and the folder compose reads
from. It now owns which options reach compose too, the way an allow-list holds anything that opens access (ADR 0024:
a setting that opens access fails shut). Before the command, it refuses `-f`, `--file`, `--env-file` and
`--project-directory` in every form (`-f X`, `-fX`, `-f=X`, `--file=X`), naming the option. After the command, `run`
and `exec` take only the options the door knows and the callers use, `--rm`, `-T`/`--no-tty`, `-i`/`--interactive`,
`-d`/`--detach`, `--no-deps`, `--build`, `-e`/`--env` and `-w`/`--workdir`, and refuse any other, `-v`,
`--env-from-file`, `-u` and `--entrypoint` among them. `cp` is refused whatever is found. The other commands keep
their options, since none of them reads a host path the door doesn't give. Both doors share it through the module.

**The scan (FX344).** The walk stays one folder at a time. A link or junction is no longer skipped: one whose own
name is a secret's is named, and so is a folder link that leads outside the folders being scanned, since its target
is never scanned; a folder link inside them is left, as its target is scanned on its own. A folder the walk can't
read stops every command, named, since what is in it is unknown. `Test-Tracked` lets a file pass only when it is a
template as well.

**The build (FX345).** `Assert-MayRun` takes the clone: while a found file lies under it, `build` is refused with the
rest, naming why.

**The mount check (FX346).** `Get-MountedFolder` answers "none" only when `docker ps -q` succeeds and lists nothing.
Docker not installed, `docker ps` failing or `docker inspect` failing stops `settings.ps1`, naming what failed.

**The state walk (FX347).** `CheckNoLinks` walks a stack of folders itself: each entry that is a link is noted and
never gone into, each plain folder is pushed.

**Pictures.** Only the overview is drawn. No type, host, call or object changes shape: the plan changes what three
PowerShell functions and one C# method check.

| What | Folder | Namespace or kind | Step |
|---|---|---|---|
| `Find-ComposeCommand`, a new `Assert-ComposeArguments` | `src/tools/StackSecrets/` | PowerShell module | 2 |
| Both `up.ps1` | `demos/louis-agent/docker/`, `src/site/docker/` | PowerShell | 2, 4 |
| `Find-StraySecret`, `Test-Tracked` | `src/tools/StackSecrets/` | PowerShell module | 3 |
| `Assert-MayRun` | `src/tools/StackSecrets/` | PowerShell module | 4 |
| `Get-MountedFolder` | `src/tools/StackSecrets/` | PowerShell module | 5 |
| `StateFolderGuard.CheckNoLinks` | `demos/louis-agent/hosts/LouisAgent.Orchestrator/Startup/` | `LouisAgent.Orchestrator.Startup` | 6 |
| `StandInDocker` (a failing `ps` and `inspect`, no docker at all) | `src/tests/shared/LouisAgent.Testing/Secrets/` | `LouisAgent.Testing.Secrets` | 5 |
| `UpScriptTests`, `SiteUpScriptTests`, `SettingsScriptTests`, `SiteSettingsScriptTests` | the two integration projects | Tests | 2 to 5 |
| `StateFolderLinksTests` | `LouisAgent.Orchestrator.IntegrationTests` | Tests | 6 |

**What is reused.** The door's allow-list of commands while a file is found, grown into one of options. The stand-in
docker and `StackClone`, and `StackClone.MakeLink`, which makes a junction where Windows can't make a symbolic link.
`Find-StraySecret`'s own walk, which FX347 copies in C#.

## Alternatives considered

Refusing only the four file options would leave `run -v` and `cp` open, which reach a host file just as well.
Reading an override file to judge its mounts would mean parsing compose's merge rules in PowerShell; refusing the
option is simpler and nothing here uses one. Following every link in the scan could loop and could leave the
machine; naming a link that leaves the scan is enough, since the door only needs to know a secret could be reached.
Listing upper- and mixed-case patterns in `.dockerignore` could never list them all, and bracket classes aren't
reliable in Docker's matcher. Letting the mount check pass with no Docker would trust a daemon that could start a
container with a restart policy the moment it comes up.

## Steps

1. **The records.** This plan, its overview, its row in the plans' index, and the five open rows in the work log's
   open table, with the counts. Docs only.
2. **FX343, the door's arguments.** Test first, in both doors' tests on the stand-in docker: `-f override.yml`,
   `-fX`, `-f=X`, `--file=X`, `--env-file X` and `--project-directory X` are refused before the command and compose
   never runs; `run -v /outside:/x`, `run --env-from-file`, `run -u 0`, `exec -u 0` and `cp` are refused; `run --rm
   -T acp-server` and `up -d --build api` still run as given.
3. **FX344, the scan.** Test first: a `.env` link to a file outside the scan is named; a folder link (a junction on
   Windows) over a folder of secrets outside the scan is named; a folder link inside the scan is not named twice; a
   folder the walk can't read stops a start, named (on Linux, `chmod 000`; skipped where the test runs as root); a
   tracked `config/.env` and a tracked `server.pem` are named, and a tracked `.env.example` passes.
4. **FX345, the build.** Test first: with `.ENV` in this clone, `build` is refused, naming why; with `.ENV` only in
   another repository under `REPOSITORIES_PATH`, `build` runs; `BuildContextTests` gains the upper-case names as the
   case the door holds instead of `.dockerignore`.
5. **FX346, the mount check.** Test first, on the stand-in docker: `docker ps` ending non-zero, and `docker inspect`
   ending non-zero, each stop both `settings.ps1`, named, with nothing written; no docker on the PATH stops them too;
   `docker ps` listing nothing lets them write.
6. **FX347, the state walk.** Test first: a folder link in `/state` that points back at `/state` is named and the
   check ends; a link two folders down is named; a plain tree passes.
7. **The docs.** Both doors' synopses, the docker README's door paragraph, both `SETUP.md`s, the orchestrator's
   design doc, and the safety catalogue's WS5 row. Docs only.
8. **Close.** The five fixes' rows in the fixes table, done, with their symptoms and causes from *Context*, their
   done rows in the work log, this plan deleted.

## Verification

The tests of what each step touches while it is built: both integration projects, `LouisAgent.Coding.Catalog.Tests`
and the orchestrator's two projects. Before the pull request, `main` merged in and the full suite of unit tests. By
hand on this PC, read-only: `up.ps1 -f x config` and `up.ps1 cp a api:/b` are refused with compose never run, and
both doors' `config --quiet` still pass or name what they named before.

**Done when:** the door hands compose only its own file, `.env` and project folder, and runs `run` and `exec` only
with the options it knows, with `cp` refused; the scan names a secret-named link and a link out of the scan, stops on
a folder it can't read, and lets a tracked file pass only when it is a template; `build` is refused while a found
file lies in the clone; `settings.ps1` stops when Docker can't say what is mounted; the state walk never goes into a
link; and each fix's row is done.

## Concepts

Fail closed and complete mediation (*Skill 12, safety and guardrails*): a check that can't see everything stops
rather than passing, and every way into the boundary, each option of a command as well as the command, goes
through the same door. Allow-lists over deny-lists, since a new option compose adds is refused until someone decides
it is safe.

## Approved during the build
