# FX339 to FX342: four holes a boundary review found

![FX339 to FX342: both stacks' secrets move out of every repository behind one start script per stack, the replay's log moves off the state volume, and each image refuses a git too old for the repositories' trust line](diagrams/FX339-342-boundary-holes-overview.svg)

> **Plan for a bundle of four fixes, one branch and one pull request, approved by Louis on 2026-12-04 ("finish unattended").** Each fix keeps
> its own id, rows and tests. **Branch:** `fix/FX339-342-boundary-holes`, off `main` at `fb5f17a43`. Reviewed
> twice on 2026-12-04, by an outside review and by `/review-a-plan` in a fresh thread; both are worked in below.

## Context

**Where they came from.** F42.1's first tries ran `/review-a-boundary` on three commits on 2026-12-04, as fresh Opus
subagents. On `ec9037b83` and `aea00d6bb` it found four holes still open on `main`, each shown in a throwaway
container and checked again in the code:

| Id | What is wrong | Where |
|---|---|---|
| FX339 | Every process the coding stack starts can read both stacks' secrets: `${REPOSITORIES_PATH}` holds this clone, and every service mounts it at `/repositories` with no cover. The empty volumes only cover `/workspace`. And every image's build stage copies the whole repository, `secrets/` folders too, into the local build cache | `demos/louis-agent/docker/docker-compose.yml`, the `volumes` of all four services; `.dockerignore` |
| FX340 | The orchestrator runs as root and writes its records into `/state`, which the image gives to the runner, so code the runner runs can swap a record for a link and root writes through it | `Dockerfile.orchestrator:22` |
| FX341 | A state volume made before FX336 stays root's, so a replay, run as the runner, can't write its log | The same line, and the guide's `-v orchestrator-state:/state` |
| FX342 | Git as the runner refuses every repository under `/repositories` | The acp and mcp images on Louis's PC, built 2026-11-05 on the old Ubuntu 24.04 base with git 2.43 |

**What was looked up.** `mcr.microsoft.com/dotnet/sdk:11.0` is Ubuntu 26.04 with git 2.53 (a throwaway container,
2026-12-04, and dotnet-docker's [README.sdk.md](https://github.com/dotnet/dotnet-docker/blob/main/README.sdk.md)).
Git's [safe.adoc](https://raw.githubusercontent.com/git/git/master/Documentation/config/safe.adoc) says a
`safe.directory` ending in `/*` trusts every repository under it, from 2.46
([release notes](https://raw.githubusercontent.com/git/git/master/Documentation/RelNotes/2.46.0.adoc)). So FX342 is
stale local images, not `main`: images built from `main` already honour the line. Compose fills `${…}` first from the
shell, then from the `--env-file`, and `${VAR:?message}` stops with the message when the variable is missing
([interpolation](https://docs.docker.com/reference/compose-file/interpolation/),
[how-to](https://docs.docker.com/compose/how-tos/environment-variables/variable-interpolation/)); an `env_file` path
is read relative to the compose file. A `.dockerignore` takes `**` for any depth, and a Dockerfile-specific ignore
file wins over the context's own ([build context](https://docs.docker.com/build/concepts/context/)). Rider's two
templates in `demos/louis-agent/config/rider/` start the coding containers with `docker compose … run` directly.

**Louis's picks, 2026-12-04, on cards, the reviews' included.**

- **One invariant for both stacks:** "No stack's secrets file may live inside any repository accessible to the
  agent." The coding stack's and the sites' secrets both move, and both `secrets/` folders stay out of every build.
- **A folder per stack, named in its `config/.env`:** `SECRETS_FOLDER` for the coding stack, `SITE_SECRETS_FOLDER`
  for the sites, which gain a `config/.env` of their own. Each is an absolute path that resolves outside this clone
  and `REPOSITORIES_PATH` (read from the coding stack's `.env`). "The repository knows where the secrets are, but
  never owns the secrets themselves." The names pass the secret-name guard by an exact allow-list.
- **The settings scripts** write each file from the store atomically, never empty or half written when the store
  can't be read, the sites' two files both read before either is replaced. On Linux the folder is 0700 and the files
  0600, and a folder others can write is refused. They need PowerShell 7.
- **No repository workflow runs compose directly.** Each stack's `up.ps1` is its one door (Facade): it scans every
  repository the agent can reach, checks its folder, sets that folder in compose's own environment so an inherited
  one can't override it, passes `--env-file`, and passes the rest of its arguments to compose, returning compose's
  exit code. Its compose file and `.env` come from `$PSScriptRoot`, so it works from any folder. Nothing is written to
  stdout of its own, so ACP and MCP over stdio stay clean. Rider's templates, the guides and the showroom script
  call it.
- **The scan covers every repository under `REPOSITORIES_PATH`,** not only this clone: the git-ignored files of each
  one, refused when named like a secrets file (`.env` and `.env.*`, `secrets*`, `*.pem`, `*.key`, `*.pfx`, an
  example allowed), each path named and never read. A stack's own `config/.env` passes when its names pass the
  secret-name guard, which reads names, never values. On 2026-12-04 an older clone there, `louis-agent-solution`,
  held two such files.
- **While anything is found, the door is an allow-list:** teardown and read-only commands pass (`down`, `stop`,
  `build`, `config`, `ps`, `logs`, `images`), and everything else, `up`, `run`, `start`, `restart`, `exec`, `create`
  and any it doesn't know, is refused. With nothing found, every command passes.
- **An old file in the repository is never moved or deleted by a script:** "populate the external file, inspect it,
  delete the old file yourself, then start the stack".
- **A missing secrets file stops compose** (`required: true`), and the empty volumes over both secrets folders go,
  last, once the door and its tests are in.
- **Every place that names the old folders changes,** and a ratchet test keeps them from coming back.
- **The replay's log moves off the volume** to `/replay`, made by the image and owned by the runner, under a setting
  named `Orchestrator:ReplayErrorsDirectory`. `/state` stays root's, and the orchestrator refuses to start when its
  runner can write the state folder, or when the check can't show it can't, naming the folder. The guide says how an
  older volume is repaired without losing its records.
- **`.dockerignore` comes first,** before the door lets any `build` through.
- **FX342: no PPA.** The pick of the git-core PPA rested on git 2.43 in the base, which the code showed wrong, so it
  is withdrawn: the four images are rebuilt, and each fails its build when its git is under 2.46.
- **The scripts' behaviour is proved by running them,** with `pwsh`, in integration tests.
- **All four in one bundle**, then F42.1 resumes.

## Design

**The door (FX339).** `demos/louis-agent/docker/up.ps1` and `src/site/docker/up.ps1` are the only way a repository
workflow starts a stack. Each one reads its stack's `config/.env`, checks the folder, scans every repository under
`REPOSITORIES_PATH` (this clone's two old secrets folders among them), and runs
`docker compose -f <its compose file> --env-file <its .env>`, both absolute from `$PSScriptRoot`, with the folder
set in compose's environment and the rest of its own arguments after, the allow-list deciding while anything is
found. Rider's templates become `pwsh -NoProfile -File …/up.ps1 run --rm -T acp-server`.

**The folders (FX339).** Each compose file reads `${SECRETS_FOLDER:?…}/secrets.env` (the sites'
`${SITE_SECRETS_FOLDER:?…}/secrets.site.env` and `secrets.framework.env`) with `required: true`. Each settings script
reads its folder, resolves it (case, `..`, a junction or a link) and refuses it inside the clone or
`REPOSITORIES_PATH`, makes it when missing, and writes each file to a temporary name in that folder before moving
it over the old one with `File.Move(…, true)`. `.dockerignore` gains `**/secrets/`. `.gitignore` keeps both old
folders ignored, so an old file not yet deleted is never committed.

**The replay's log (FX340, FX341).** `OrchestratorOptions` gains `ReplayErrorsDirectory`, read from
`Orchestrator:ReplayErrorsDirectory`, beside `ErrorLogPath` and `CommsLogPath`; `appsettings.Docker.json` sets
`/replay`. `FixChecks.ReplayRequest` writes `ERROR_LOG_PATH` there. The image makes `/replay` for the runner, before
`ReplayRequest`'s `Directory.CreateDirectory` ever runs, and no longer gives it `/state`. At start, with a runner
account set, the orchestrator runs `test -w <state folder>` as that account through `ProcessRunner`, its arguments
as data, and refuses to start on any answer but "can't write", which holds owner, group and ACL alike.

**The images' git (FX342).** Each of the four images ends its git setup with a line that fails the build when
`git --version` is under 2.46. The `safe.directory` lines stay.

**Pictures.** Only the overview is drawn: no type, host or call changes shape. The plan adds one setting and four
scripts, and changes what five images check and two compose files mount.

| What | Folder | Namespace or kind | Step |
|---|---|---|---|
| `settings.ps1` (coding), `settings.ps1`, `config/.env.example` (sites) | `demos/louis-agent/docker/`, `src/site/docker/`, `src/site/config/` | PowerShell | 3, 4 |
| `up.ps1` (both stacks) | `demos/louis-agent/docker/`, `src/site/docker/` | PowerShell | 5 |
| Rider's templates, `record-showroom.sh`, `run-an-eval.md`'s command | `demos/louis-agent/config/rider/`, `src/site/recordings/`, `src/docs/guides/` | JSON, shell | 6 |
| `.dockerignore` | the root | Docker | 2 |
| Both `docker-compose.yml` | `demos/louis-agent/docker/`, `src/site/docker/` | Compose | 7 |
| `OrchestratorSettings`, `OrchestratorOptions`: `ReplayErrorsDirectory`; the start's write check | `demos/louis-agent/hosts/LouisAgent.Orchestrator/` | `LouisAgent.Orchestrator` | 9 |
| `FixChecks.ReplayRequest` | `…/Tools/Checks/` | `LouisAgent.Orchestrator.Tools.Checks` | 9 |
| `Dockerfile.orchestrator` and the other three images | `demos/louis-agent/docker/images/` | Docker | 9, 10 |
| The scripts' behaviour tests (new) | the coding catalogue's integration tests | Tests | 3, 4, 5 |
| `CodingAppSettingsTests`, `StackChildrenTests`, `DeployFilesTests`, `OrchestratorAppSettingsTests`, `OrchestratorSettingsTests` | their projects | Tests | 2 to 10 |

**What is reused.** The settings scripts' store reading and value checks. The integration projects' way of skipping
a test whose tool is missing, as `Outside.Tool`'s tests do. `StackChildrenTests.NothingNamesASecretsFileInConfig`'s
ratchet, grown. `ProcessRunner`, `ChildAccount` and `RunAs` as they are, and `StackChildrenTests.Runner` as the one
name of the runner.

## Alternatives considered

Keeping the empty volumes and adding one over each copy under `/repositories` was the smallest change, but every new
clone would need its own line, the trap FX337 already fell into. Refusing a `REPOSITORIES_PATH` that holds the clone
would break Louis's own layout. A guard inside compose can't say "outside the repository" or "this other file is
gone". Checks inside the programs would teach host code a demo's layout, and the sites' containers don't mount the
repository at all. The git-core PPA would add an untrusted package source for a hole the base had already closed.

## Steps

1. **The records.** This plan, its overview, its row in the plans' index, and the four open rows in the work log's
   open table, with the counts. Docs only. Done at `803589bff`, and this revision.
2. **FX339, the build context.** Test first: no build context either stack's compose names holds a file under
   `demos/louis-agent/secrets/` or `src/site/secrets/`, read by Docker's own pattern rules from the root
   `.dockerignore`, and no Dockerfile-specific ignore file exists. Then `**/secrets/` goes in.
3. **FX339, the coding stack's settings script.** Test first, run with `pwsh` on a temporary folder and a fake store:
   it refuses a relative folder and one that resolves inside the clone or `REPOSITORIES_PATH` (another case, `..`, a
   junction, a parent inside), lets `SECRETS_FOLDER` past the secret-name guard and nothing else, leaves the old file
   whole when the store can't be read, writes its temporary file in the folder, and makes the folder 0700 and the
   file 0600 on Linux. `CodingAppSettingsTests`' two script tests change with it.
4. **FX339, the sites' settings script and `.env`.** The same, for `SITE_SECRETS_FOLDER`, with `config/.env.example`,
   `.env` allowed in `$MayStay`, `REPOSITORIES_PATH` read from the coding stack's `.env`, and both files read before
   either is replaced.
5. **FX339, both `up.ps1`.** Test first, with `pwsh`, temporary repositories and a stand-in for `docker` that
   records its arguments: a secrets-named ignored file in any repository under `REPOSITORIES_PATH` is named and never
   read, in both scripts; a `config/.env` whose names pass the guard is allowed; while anything is found, `down`,
   `stop`, `build`, `config`, `ps`, `logs` and `images` pass and `up`, `run`, `start`, `restart`, `exec`, `create`
   and an unknown command are refused; an inherited folder inside a repository is overridden by the checked one; run
   from an unrelated folder it still finds its compose file and `.env`; the arguments and the exit code pass
   through; and nothing of the script's own reaches stdout.
6. **FX339, every caller.** Rider's two templates, the showroom script and `run-an-eval.md`'s command go through
   `up.ps1` or the new folder. Test first: the grown ratchet fails on any file that names the old folders as where
   secrets live, or starts a stack's compose other than through `up.ps1` (the `.gitignore` lines, `.dockerignore`'s
   and `up.ps1`'s own allowed).
7. **FX339, both compose files.** Test first: each service reads its file from `${…:?}` with `required: true`, and no
   empty volume lies over a secrets folder. `StackChildrenTests.SecretFolders`,
   `EachFolderLaidOverEmpty_HoldsOnlySecrets`, `EveryServiceThatMountsTheRepository_FindsTheSecretsFoldersEmpty`,
   `CodingAppSettingsTests.TheStacksSecrets_AreTheFileItsScriptWrites_KeptOutOfGit` and `DeployFilesTests`' secrets
   lines change with it. The covers go here, once the door, its tests and Rider's change are in.
8. **FX339, the docs.** Both `config/` READMEs and `.env.example`s, both stacks' guides and READMEs, `SETUP.md`
   (both), `QUICK_START_AGENT.md`, `get-started.md`, `change-the-site.md`, architecture pages 07 and 08, the
   `LouisAgent.Site` and `LouisAgent.SiteFramework` project docs, both compose headers and script synopses, and the
   safety catalogue's row. Docs only.
9. **FX340 and FX341, the replay's log and the state folder.** Test first: `OrchestratorSettingsTests` reads
   `ReplayErrorsDirectory`; `OrchestratorAppSettingsTests` finds it in `appsettings.json`; the orchestrator's image
   gives the runner `/replay` and no `/state`, by `StackChildrenTests.Runner`, the name `RunAs` holds
   (`TheOrchestratorsImage_MakesTheRunner_TrustsOnlyTheService_AndGivesItTheState` changes with it); and the start
   refuses when the runner's write check says it can write, fails or gives no answer. The orchestrator's guide says
   how an older volume is repaired without losing its records.
10. **FX342, the images' git.** Test first: each of the four images fails its build under git 2.46.
11. **Close.** The four fixes' rows in the fixes table, done, with their symptoms and causes from *Context*, their
    done rows in the work log, the orchestrator's and the stacks' docs checked against the code, this plan deleted.

## Verification

The tests of what each step touches while it is built. Before the pull request, `main` merged in and the full suite
of unit tests. By hand, with Louis, after step 10: `docker compose build` for all four coding images through `up.ps1`;
git as the runner reads a root-owned repository under `/repositories` in each; `up.ps1` refuses with an old file,
then starts the stack once Louis has deleted it; a child as the runner finds no secrets file under `/workspace` or
`/repositories` (`test -r`, never printing it); `docker compose config` without the env-file stops on the missing
folder; and `docker buildx prune --all` on each builder `docker buildx ls` lists clears what the caches held, since a
plain `docker builder prune` leaves unused cache that isn't dangling.

**Done when:** both stacks read their secrets from a folder outside every repository and start only through `up.ps1`,
which refuses while any repository under `REPOSITORIES_PATH` holds a secrets file; no build context holds a `secrets/`
folder; no image gives the runner `/state`, and the orchestrator refuses a state folder its runner can write; the replay
writes under `/replay`; each image refuses a git under 2.46 and git as the runner reads a repository under
`/repositories`; and each fix's row is done.

## Concepts

Defence in depth and the threat model's trust boundaries (*Skill 12, safety and guardrails*): a secret is kept out of
reach by where it lives, not by a cover laid over it, and one door in front of a stack means a check can't be
skipped by the way it is started. The lifecycle lens, an older volume, an older clone, a stale image, a build cache,
as places holes hide.

## Approved during the build

- **One script module for the four scripts** (2026-12-04, `/investigate-a-finding`'s pick, taken under Louis's
  "findings goes to investigate"). The shared PowerShell, the folder checks, the atomic write and the scan, is one
  module, `src/tools/StackSecrets/StackSecrets.psm1`, which all four scripts import from `$PSScriptRoot`. It sets
  its own `$ErrorActionPreference` and strict mode, exports an explicit list, and writes nothing to stdout.
- **Steps 9 and 10 before 3 to 5** (2026-12-04). PowerShell 7 isn't installed on Louis's PC, so the scripts' tests
  can't be seen failing there; installing it is his to decide. The orchestrator's and the images' steps need no
  `pwsh`, so they go first.
- **The sites' scripts read nothing from `demos/`** (2026-12-04, `/investigate-a-finding`'s pick, taken under the
  same word). Reading the coding stack's `.env` from `src/site/` would break the framework split (ADR 0074). So
  `src/site/docker/settings.ps1` refuses a `SITE_SECRETS_FOLDER` inside this clone or inside any git work tree, and
  the sites' `up.ps1` scans only its own clone. The coding stack is the only one that mounts `/repositories`, so its
  `up.ps1` holds the invariant for every stack. It scans the ignored files of every repository under
  `REPOSITORIES_PATH`, and also every file there that sits in no repository. Its test covers a loose
  `secrets.site.env` under `REPOSITORIES_PATH`. This replaces the Context's "(read from the coding stack's `.env`)"
  and step 4's matching words.
- **Two projects hold the scripts' tests** (2026-12-04, `/investigate-a-finding`'s pick, taken under the same word).
  `demos/louis-agent/tests/LouisAgent.Coding.Catalog.IntegrationTests` tests the coding stack's two scripts, and
  `src/tests/site/LouisAgent.Site.IntegrationTests` tests the module and the sites' two scripts, each the sibling of
  the unit project that already reads those files, so a test sits on the side it proves (ADR 0074). The plan's "the
  coding catalogue's integration tests" is the first of the two.
- **PowerShell 7 is installed on Louis's PC** (2026-12-04, his pick "You install pwsh 7"), so steps 3 to 8 are
  built test-first here, and CI's Ubuntu runs the same tests.
