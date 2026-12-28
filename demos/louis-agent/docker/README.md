# docker/: the coding agent's images and the stacks that run on this PC

> **Reference.** What each file here is. **Elsewhere:** the commands and settings in the
> [development guide](../../../src/docs/guides/get-started.md) and [Setup](../docs/SETUP.md); where each service runs
> in the [deployment view](../../../src/docs/architecture/07-deployment-view.md); Puls's own stack in
> [its docker/](https://github.com/bosbevk/louis-agent/blob/puls-moved-out/demos/puls/docker/README.md).

| File | What it is |
|---|---|
| `docker-compose.yml` | The code-review app and Rider's servers: `api` (5082; the framework's site, `src/site/docker`, is on 5080), `acp-server`, `mcp-server`, `local-agent`; Ollama under the `ollama`, `ollama-nvidia` and `ollama-amd` profiles |
| `docker-compose.observability.yml` | The dashboard this stack, the sites' and Rider send their logs and traces to (F52): the standalone Aspire dashboard, its page on 18888 and OTLP over gRPC on 4317, kept in memory only. Started once with `docker compose -f demos/louis-agent/docker/docker-compose.observability.yml up -d`, the one command that takes no `--env-file` |
| `up.ps1` | The one way to run this stack's compose: it checks the secrets folder and looks for stray secrets first, then runs `docker compose` with your arguments (below) |
| `settings.ps1` | Writes `secrets.env` into the folder `config/.env` names as `SECRETS_FOLDER`, from your user secrets (`louis-agent`) |
| `images/Dockerfile.*` | One per host: `api`, `acp-server`, `mcp-server`, `agent` (the CLI), `orchestrator`, `site`. All build from the repo root |
| `images/ollama/` | Ollama with its model pulled on first start: CPU, NVIDIA and AMD variants, and their entrypoint |

Every compose command goes through `up.ps1`, which hands compose this file and `config/.env` by their full paths, then
your arguments, and every port binds to `127.0.0.1`:

```bash
pwsh demos/louis-agent/docker/up.ps1 up -d --build api
```

The door owns which files compose reads, so before the command it takes only `--profile`, `-p` (`--project-name`),
`--ansi`, `--progress`, `--parallel`, `--dry-run`, `--compatibility` and `--all-resources`. Anything else there is
refused, `-f`, `--env-file` and `--project-directory` among them, and compose's hidden `--workdir`, which does what
`--project-directory` does: another compose file or project folder could mount any folder of your PC.

It runs only the commands a stack needs: `up`, `down`, `stop`, `start`, `restart`, `build`, `pull`, `ps`, `logs`,
`images`, `config`, `run` and `exec`. Each takes only the options its own `docker compose <command> --help` lists
that reach nothing of yours, and `src/tools/StackSecrets/ComposeDoor.psm1` holds the list. So `cp`, `export`,
`publish`, `bridge` and the rest never run, and neither do `config -o` or `--environment`, `up --watch` or
`build --ssh`: each would copy a host file in, write one out, watch one, forward your SSH agent or print your shell's
environment. `run` and `exec` take theirs only up to the service's name, `--rm`, `-T`, `-i`, `-d`, `--no-deps`,
`--build`, `-e` and `-w` among them. Whatever follows the service is the container's own command, and the door leaves
it alone. `config` always reaches compose with `--no-env-resolution`, so what it prints names the secrets file but
holds none of its values.

Then it checks three things. `config/.env` may name only `SECRETS_FOLDER` and what the compose file reads, as
`docker compose config --variables` lists it, so no secret, connection string or salt sits where the containers can
read it. The folder it names as `SECRETS_FOLDER` must be a plain absolute path outside this clone, outside
`REPOSITORIES_PATH` and outside any git work tree. The door hands that folder to compose as `STACK_SECRETS_FOLDER`, a
name no file sets, and `REPOSITORIES_PATH` as it read and scanned it, over anything your shell holds; the services
read `secrets.env` from that folder and stop when it, the file or the name is missing, so compose started any other
way stops.

Last, it looks through the clone and everything under `REPOSITORIES_PATH` for a file named like a secret: a `.env` of
any kind or a name ending in `.env` (`prod.env`), direnv's `.envrc` and act's `.secrets`, `secrets` with nothing after
it or anything but a letter (`secrets.env`, `secrets-dev.json`, but not `SecretStore.cs`), an SSH key (`id_rsa`,
`id_ed25519`), `credentials.json`, a `.pem`, `.key` or `.pfx`, in any case: the same names the agent's file tools
never read and the build leaves out. Only templates (`.example`, `.sample`, `.template`) are left alone, and
this clone's three stacks' `config/.env`, the sites' and the starter's each while it names only what its own compose
file reads; a file git holds is named like any other, since being tracked doesn't make it empty. It names a link too
when it is named like a secret or leads to a file that is, any link, a file's or a folder's, that leads out of what it scans,
since nothing behind it was looked at, and a link it can't follow, as one made inside a Linux container looks on
Windows. It never goes into a link, `.git`, `node_modules` or `site-packages`, and it names a folder it can't read,
since what lies in it is unknown. While anything is found it names each on stderr, never
reading it, and lets only `down`, `stop`, `config`, `ps`, `logs` and `images` through, and `build` while none of it
lies in this clone: the build sends the clone to Docker, whose `.dockerignore` matches a name's case exactly. Move each
file it names out of every repository, or delete it, and start again.

The skills belong to the `api` service alone. They live in the named volume `skills`, which only `api` mounts, at
`/skills`, and which outlives a rebuild. The first time the API needs them it plants the demo's `skills/` into the
empty volume from a copy in its image. The other three services ask the API for every skill, with the API's own key
that `settings.ps1` writes into `secrets.env` as `Agent__SkillAuthorityApiKey`
([ADR 0141](../../../src/docs/adr/0141-one-process-owns-the-skills.md)). It writes the same key once more as
`Agent__PeerKeys__self`, since the API asks itself as its peer `self` when the triage manager asks its
investigator, and only that peer is sent it. In all four services, whatever the agent
starts, a script, git or a dotnet build, runs as `skill-runner`, the user each image makes, named by
`Agent:Scripts:RunAs` in each program's `appsettings.Docker.json`. It can read the volume but not write it. It has a
home of its own, `/home/skill-runner`, where git, dotnet and Python keep their files and where its Python venv lives,
and git trusts `/workspace` and every repository under `/repositories` for it. No secrets file lies in what the
services mount, so neither the agent's file tools nor a child can read one there.

The keys behind every sign-in, once accounts are on, live in the named volume `sign-in-keys`, which only `api` mounts,
at `/sign-in-keys`. The image makes that folder root's alone, so `skill-runner` can't reach it. They aren't encrypted
where they lie, so keep a copy of the volume as you keep a password. Without them everybody signs in again
([Setup](../../../src/docs/SETUP.md#the-keys-behind-every-sign-in)).

`skill-runner` must be able to write the repo and the repositories it works on, since git commits and builds there as
that user. On Docker Desktop for Windows a bind mount is open to every user, so nothing is needed, and the runner keeps
its default ids, 10001. On a Linux host a mount keeps the host's owner and mode, so the runner must be you: set
`RUNNER_UID` and `RUNNER_GID` in `config/.env` to what `id -u` and `id -g` print, and build the images again with `pwsh
demos/louis-agent/docker/up.ps1 build`. Compose hands them to each image, which makes the runner with those ids; a user
the base image already has at that uid, such as its `ubuntu` at 1000, gives it up, and a build with 0, root, stops. This
holds for Docker as it usually runs on Linux, as root. Rootless Docker and a daemon with user-namespace remapping map a
container's ids onto other host ids, so there the runner's ids no longer match yours, and that setup isn't supported.

The API's own git runs as the runner too, so the Changes and Branches tabs stage and commit as you. A stack that ran
before this was so let the API's git write as root, and on a Linux host that leaves folders under `.git` that are
root's, so a later commit fails with git's "insufficient permission for adding an object to repository database". Hand
them back once, while the stack is down: `sudo chown -R "$(id -u):$(id -g)" .git` in the repo, and the same in each
repository under the repositories folder. On Docker Desktop for Windows nothing is needed.
`/skills` stays the API's named volume, root's, and the runner never writes it, whatever its ids. To start
the skills again from the seed, remove the volume, `docker volume rm louis-agent_skills`, while the stack is down. To
take in a newer seed and keep the skills there, ask the API's `POST /v1/skills/seed` for its version.
