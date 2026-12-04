# docker/: the coding agent's images and the stacks that run on this PC

> **Reference.** What each file here is. **Elsewhere:** the commands and settings in the
> [development guide](../../../src/docs/guides/get-started.md) and [Setup](../docs/SETUP.md); where each service runs
> in the [deployment view](../../../src/docs/architecture/07-deployment-view.md); Puls's own stack in
> [its docker/](https://github.com/bosbevk/louis-agent/blob/puls-moved-out/demos/puls/docker/README.md).

| File | What it is |
|---|---|
| `docker-compose.yml` | The code-review app and Rider's servers: `api` (5082; the framework's site, `src/site/docker`, is on 5080), `acp-server`, `mcp-server`, `local-agent`; Ollama under the `ollama`, `ollama-nvidia` and `ollama-amd` profiles |
| `docker-compose.observability.yml` | The dashboard both stacks and Rider send their logs and traces to (F52): the standalone Aspire dashboard, its page on 18888 and OTLP over gRPC on 4317, kept in memory only. Started once with `docker compose -f demos/louis-agent/docker/docker-compose.observability.yml up -d`, the one command that takes no `--env-file` |
| `up.ps1` | The one way to run this stack's compose: it checks the secrets folder and looks for stray secrets first, then runs `docker compose` with your arguments (below) |
| `settings.ps1` | Writes `secrets.env` into the folder `config/.env` names as `SECRETS_FOLDER`, from your user secrets (`louis-agent`) |
| `images/Dockerfile.*` | One per host: `api`, `acp-server`, `mcp-server`, `agent` (the CLI), `orchestrator`, `site`. All build from the repo root |
| `images/ollama/` | Ollama with its model pulled on first start: CPU, NVIDIA and AMD variants, and their entrypoint |

Every compose command goes through `up.ps1`, which hands compose this file and `config/.env` by their full paths, then
your arguments as you gave them, and every port binds to `127.0.0.1`:

```bash
pwsh demos/louis-agent/docker/up.ps1 up -d --build api
```

The door checks two things first. The folder `config/.env` names as `SECRETS_FOLDER` must be an absolute path
outside this clone, outside `REPOSITORIES_PATH` and outside any git work tree, and it hands that folder to compose,
whose services read `secrets.env` from it and stop when the folder or the file is missing. Then it looks through the
clone and everything under `REPOSITORIES_PATH` for a file named like a secret: a `.env` of any kind, `secrets*`, a
`.pem`, `.key` or `.pfx`. Templates, a stack's `config/.env` that names no secret, and files git holds are left
alone. While one is found it names each on stderr, never reading it, and lets only `down`, `stop`, `build`,
`config`, `ps`, `logs` and `images` through, so nothing starts where the agent could read a secret. Move each file it
names out of every repository, or delete it, and start again.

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

`skill-runner` must be able to write the repo and the repositories it works on, since git commits and builds there as
that user. On Docker Desktop for Windows a bind mount is open to every user, so nothing is needed, and the runner keeps
its default ids, 10001. On a Linux host a mount keeps the host's owner and mode, so the runner must be you: set
`RUNNER_UID` and `RUNNER_GID` in `config/.env` to what `id -u` and `id -g` print, and build the images again with
`docker compose build`. Compose hands them to each image, which makes the runner with those ids; a user the base image
already has at that uid, such as its `ubuntu` at 1000, gives it up, and a build with 0, root, stops. This holds for
Docker as it usually runs on Linux, as root. Rootless Docker and a daemon with user-namespace remapping map a
container's ids onto other host ids, so there the runner's ids no longer match yours, and that setup isn't supported.
`/skills` stays the API's named volume, root's, and the runner never writes it, whatever its ids. To start
the skills again from the seed, remove the volume, `docker volume rm louis-agent_skills`, while the stack is down. To
take in a newer seed and keep the skills there, ask the API's `POST /v1/skills/seed` for its version.
