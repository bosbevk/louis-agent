# FX339 to FX342: four holes a boundary review found

![FX339 to FX342: both stacks' secrets move out of every repository behind a start script, the replay's log moves off the state volume, and the images get a git that reads the repositories' trust line](diagrams/FX339-342-boundary-holes-overview.svg)

> **Plan for a bundle of four fixes, one branch and one pull request, waiting for Louis's approval.** Each fix keeps
> its own id, rows and tests. **Branch:** `fix/FX339-342-boundary-holes`, off `main` at `fb5f17a43`.

## Context

**Where they came from.** F42.1's first tries ran `/review-a-boundary` on three commits on 2026-12-04, as fresh Opus
subagents. On `ec9037b83` and `aea00d6bb` it found four holes still open on `main`, each shown in a throwaway
container and checked again in the code:

| Id | What is wrong | Where |
|---|---|---|
| FX339 | Every process the coding stack starts can read both stacks' secrets: `${REPOSITORIES_PATH}` holds this clone, and every service mounts it at `/repositories` with no cover. The empty volumes only cover `/workspace` | `demos/louis-agent/docker/docker-compose.yml`, the `volumes` of all four services |
| FX340 | The orchestrator runs as root and writes its records into `/state`, which the image gives to the runner, so code the runner runs can swap a record for a link and root writes through it | `Dockerfile.orchestrator:22` |
| FX341 | A state volume made before FX336 stays root's, so a replay, run as the runner, can't write its log | The same line, and the guide's `-v orchestrator-state:/state` |
| FX342 | `safe.directory '/repositories/*'` matches only from git 2.46, and the images ship git 2.43, so git as the runner refuses every repository under `/repositories` | The four images' `safe.directory` line |

Git's [2.46.0 release notes](https://chromium.googlesource.com/external/gitster/git-htmldocs/+/4e52e762bc7809ce2cd375fcce650ca39efcf4e8/RelNotes/2.46.0.adoc)
say the knob was "updated to optionally allow leading path matches". Compose reads an `env_file` path relative to
the compose file and fills `${…}` from the shell or the `--env-file`
([interpolation](https://docs.docker.com/reference/compose-file/interpolation/)), and `${VAR:?message}` stops with
the message when the variable is missing.

**Louis's picks, 2026-12-04, on cards.**

- **One invariant for both stacks:** "No stack's secrets file may live inside any repository accessible to the
  agent." The coding stack's and the sites' secrets both move.
- **A folder per stack, named in its `config/.env`:** `SECRETS_FOLDER` for the coding stack, `SITE_SECRETS_FOLDER`
  for the sites. Each is an absolute path that resolves outside both this clone and `REPOSITORIES_PATH`, and compose
  refuses to start without it. "The repository knows where the secrets are, but never owns the secrets themselves."
  The file names inside stay as today.
- **The settings scripts** write the new files from the store, atomically, never empty or half written when the
  store can't be read, and create the folder safely, without moving or overwriting anything else.
- **An old file in the repository is never moved or deleted by a script.** A new start script per stack, `up.ps1`,
  names it (its path, never its contents) and refuses to start the stack until Louis deletes it. The settings
  script still writes the new file, so the move can be finished: "populate the external file, inspect it, delete
  the old file yourself, then start the stack". The guides start each stack with `up.ps1`.
- **The empty volumes over both secrets folders go**, since nothing secret is there any more.
- **The replay's log moves off the volume** to `/replay`, made by the image and owned by the runner, with no volume
  over it. `/state` stays root's. Nothing reads the log, so losing it on a restart costs nothing, and an older state
  volume is no longer in the replay's way. `/replay`'s owner must be the account `Agent:Scripts:RunAs` names.
- **A newer git in the images**, 2.46 or later, from the git-core PPA. That pick approves the PPA as a package source.
- **All four in one bundle**, then F42.1 resumes.

**Not confirmed yet.** That `mcr.microsoft.com/dotnet/sdk:11.0` is Ubuntu 24.04 and the PPA serves it a git of 2.46
or later: step 8 proves it first, and stops there if it doesn't hold.

## Design

**Both stacks' secrets (FX339).** Each compose file reads `${SECRETS_FOLDER:?…}/secrets.env` (the sites'
`${SITE_SECRETS_FOLDER:?…}/secrets.site.env` and `secrets.framework.env`), and the empty volumes over
`demos/louis-agent/secrets` and `src/site/secrets` go. Each settings script reads its folder from its stack's
`config/.env`, refuses one that is relative or resolves inside this clone or `REPOSITORIES_PATH`, makes it when it
is missing, and writes each file to a temporary name in that folder before moving it over the old one. Each `up.ps1`
makes the same checks, refuses while an old in-repository file exists, naming it, and then runs `docker compose up`
with the arguments it was given. `.gitignore` keeps both old folders ignored, so an old file not yet deleted is never
committed.

**The replay's log (FX340, FX341).** The orchestrator gets a setting, `Orchestrator:ReplayDirectory`, whose default
in `appsettings.json` keeps today's local behaviour and whose `appsettings.Docker.json` value is `/replay`.
`FixChecks.ReplayRequest` writes `ERROR_LOG_PATH` there. The image makes `/replay` for the runner and no longer
gives it `/state`.

**The images' git (FX342).** The four images add the git-core PPA and install its git, and the `safe.directory` lines
stay as they are.

**Pictures.** Only the overview is drawn: no type, host or call changes shape. The plan adds one setting and two
scripts, and changes what four images install and two compose files mount.

| What | Folder | Namespace or kind | Step |
|---|---|---|---|
| `docker-compose.yml`, `settings.ps1`, `up.ps1` (coding) | `demos/louis-agent/docker/` | Compose, PowerShell | 2, 3, 4 |
| `docker-compose.yml`, `settings.ps1`, `up.ps1` (sites) | `src/site/docker/` | Compose, PowerShell | 5 |
| `OrchestratorSettings`, `OrchestratorOptions`: `ReplayDirectory` | `demos/louis-agent/hosts/LouisAgent.Orchestrator/` | `LouisAgent.Orchestrator` | 7 |
| `FixChecks.ReplayRequest` | `…/Tools/Checks/` | `LouisAgent.Orchestrator.Tools.Checks` | 7 |
| `Dockerfile.orchestrator` and the other three images | `demos/louis-agent/docker/images/` | Docker | 7, 8 |
| `CodingAppSettingsTests`, `StackChildrenTests` | `demos/louis-agent/tests/LouisAgent.Coding.Catalog.Tests/Host/` | Tests | 2, 3, 4, 7, 8 |
| `DeployFilesTests` | `src/tests/site/LouisAgent.Site.Tests/Deploy/` | Tests | 5 |
| `FixChecksTests` (new) | `demos/louis-agent/tests/LouisAgent.Orchestrator.Tests/Tools/Checks/` | Tests | 7 |

**What is reused.** The settings scripts' store reading and value checks, read by the same tests that read the
scripts today. `ProcessRunner`, `ChildAccount` and `RunAs` as they are.

## Steps

1. **The records.** This plan, its overview, its row in the plans' index, and the four open rows
   in the work log's open table, with the counts. Docs only.
2. **FX339, the coding stack's compose.** Test first: the compose file reads `secrets.env` from
   `${SECRETS_FOLDER:?…}` in each of its four services, and lays no empty volume over a secrets folder.
3. **FX339, the coding stack's settings script.** Test first: it reads `SECRETS_FOLDER`, refuses a relative path
   and one inside the clone or `REPOSITORIES_PATH`, writes to a temporary file and moves it, and deletes nothing in
   the old folder.
4. **FX339, the coding stack's `up.ps1`.** Test first: it refuses while `demos/louis-agent/secrets/secrets.env`
   exists, naming its path and reading nothing in it, makes the folder checks, and passes its arguments to
   `docker compose up`.
5. **FX339, the sites' stack.** Steps 2 to 4 for `src/site/docker/`, with `SITE_SECRETS_FOLDER` and its two files,
   test first in `DeployFilesTests`.
6. **FX339, the docs.** Both `.env.example` files, both stacks' guides and READMEs, `SensitiveFiles`' summary if it
   names the old place, and the safety catalogue's row. Docs only.
7. **FX340 and FX341, the replay's log.** Test first: the orchestrator's image gives the runner `/replay` and chowns
   no `/state`, naming the same user `appsettings.Docker.json`'s `RunAs` names, and `ReplayRequest`'s
   `ERROR_LOG_PATH` is under the replay directory, not the state directory.
8. **FX342, the images' git.** First a throwaway container on the SDK image proves the base and the PPA's git
   version; the plan stops here if either doesn't hold. Then test first: each of the four images installs git from
   the PPA. By hand: git as the runner in a built image reads a root-owned repository under `/repositories`.
9. **Close.** The four fixes' rows in the fixes table, done, with their symptoms and causes from *Context*, their
   done rows in the work log, the orchestrator's and the stacks' docs checked against the code, this plan deleted.

## Verification

The tests of what each step touches while it is built. Before the pull request, `main` merged in and the full suite
of unit tests. By hand, at step 8 and after the merge with Louis: `up.ps1` refuses with the old file, then starts
the stack once it is deleted, and a child as the runner finds no secrets file under `/workspace` or
`/repositories` (`test -r`, never printing it).

**Done when:** both stacks read their secrets from a folder outside every repository, and refuse to start without
it or with an old file still inside; no image gives the runner `/state`; the replay writes under `/replay`; git as
the runner reads a repository under `/repositories`; and each fix's row is done.

## Concepts

Defence in depth and the threat model's trust boundaries (*Skill 12, safety and guardrails*): a secret is kept out of
reach by where it lives, not by a cover laid over it. The lifecycle lens, an older volume, an older clone, as a
place holes hide.

## Approved during the build

Nothing yet.
