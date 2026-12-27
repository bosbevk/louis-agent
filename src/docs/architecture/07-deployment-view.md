# 7. Deployment view

> **Explanation.** Where each part runs: the Docker stacks on a developer's machine, what each one mounts, and the two
> websites in Azure. **Elsewhere:** the settings in [Setup](../SETUP.md); the Azure how-to in
> [Deploy the sites](../guides/deploy-the-sites.md).

![The deployment view: the stacks on a developer's machine, and the two sites in Azure](diagrams/07-deployment-view.svg)

## On a developer's machine

Everything runs in Docker, in a few separate stacks, each with its own compose file. The code-review stack is the
coding agent in all its doors. The framework's two websites have a second, and the starter has a third. One dashboard
collects the logs and traces of the first two. Every port is bound to `127.0.0.1` only, because these agents can run
shell commands and write files.

### The code-review stack

The coding agent's images all build and run on the .NET 11 SDK image, because the `DotNet*` tools shell out to
`dotnet`. Each one installs `git` and Python. Its services are in `demos/louis-agent/docker/docker-compose.yml`, and
their Dockerfiles in `demos/louis-agent/docker/images/`.

| Service | Dockerfile | What it is |
|---|---|---|
| `api` | `Dockerfile.api` | The HTTP API with the code-review app, on `127.0.0.1:${API_PORT:-5082}`, with a health check on `/health`. The image also carries a copy of the docs the guide reads |
| `acp-server` | `Dockerfile.acp-server` | Rider's door, run once per Rider chat with `up.ps1 run --rm -T acp-server` |
| `mcp-server` | `Dockerfile.mcp-server` | The tools over MCP. Over stdio it runs once per client with `run --rm -T mcp-server`; with `MCP_TRANSPORT=http` in compose's `.env`, which becomes its `Mcp:Transport`, it serves on `127.0.0.1:${MCP_PORT:-5090}` |
| `local-agent` | `Dockerfile.agent` | The CLI |
| `ollama` | `ollama/Dockerfile.ollama` | A local model, only with `--profile ollama` |
| `ollama-nvidia` | `ollama/Dockerfile.ollama-nvidia` | The same on an NVIDIA GPU with a 32k-token context, only with `--profile ollama-nvidia` |
| `ollama-amd` | `ollama/Dockerfile.ollama-amd` | The same on an AMD GPU (ROCm, Linux hosts) with a 32k-token context, only with `--profile ollama-amd` |

Every agent service mounts the repo at `/workspace`, its `logs/` at `/logs` and `REPOSITORIES_PATH` at
`/repositories`. Beside them, at `/audit`, every agent service mounts one more named volume, `audit`, which holds the
audit record of every tool call, and its `appsettings.Docker.json` names that folder as `Agent:AuditDirectory`. The
volume is mounted in a place of its own, beneath no folder the agent's shell and file tools can change: were it
mounted inside the logs folder, a rename there could lay a link where the mount goes, and Docker would follow the
link on the next start. A volume is ext4 inside Docker Desktop's virtual machine, so the record
gets the full guarantee of a flushed write, as far as that machine's disk and the Windows disk beneath it honour the
flush, and it is root's: the runner can't write it, and the agent's file tools, which see the
host's `logs/` through the repository, never see it. Inside the volume the lines are in a folder named for their
format, `/audit/format-4`, so a deploy and a rollback that write different shapes each keep to their own folder on
the one volume. The skills are the API's alone. They live in a named volume,
`skills`, that only the API mounts, at
`/skills`. The API plants the demo's `skills/` into it once from a copy in its image, and the other three services
ask the API for every skill over `/v1/skills`, with the API's own key ([ADR 0141](../adr/0141-one-process-owns-the-skills.md)).
Whatever the agent starts in any of the four services, a script, git or a build, runs as `skill-runner`, a user each
image makes with a home of its own, which can read the volume but not write it.

The API has one more volume of its own, `sign-in-keys`, at `/sign-in-keys`, which no other service mounts. It holds
the keys behind every sign-in once accounts are on. The image makes that folder root's alone, so `skill-runner` can't
reach it ([the accounts' doc](../projects/LouisAgent.Accounts.md#3-the-cookie)). No secrets file lies in what a
service mounts. Compose runs each program as `Docker`, so it reads its `appsettings.json` and then its
`appsettings.Docker.json`, with the model profile `LLM_PROFILE` picks as its `Llm:Profile`. Its secrets come from
`secrets.env`, which `docker/settings.ps1` writes from the developer's user secrets into the folder `config/.env`
names as `SECRETS_FOLDER`, outside every repository. Git is told `core.autocrlf=true`, because the repo is a Windows
checkout. Always start the stack through its `up.ps1`, which checks that folder, refuses to start while a file named
like a secret lies in the clone or under `REPOSITORIES_PATH`, and hands compose its own values file:

```bash
pwsh demos/louis-agent/docker/up.ps1 up -d --build api
```

The API opens the guide to visitors without a sign-in (`Api:Door:Identities`), up to 50 sessions a day. It refuses
to start without `Api:ApiKey`, unless `Api:Auth` set to `off` says so on purpose. The door and accounts can't both be
on, so turning accounts on in this stack means emptying `Api:Door:Identities`.

`Dockerfile.orchestrator` builds the orchestrator on the SDK image too, since it replays requests with `dotnet run`,
runs the watched service's tests and checks commits with git. No compose file starts it, so the image sets its own
`Docker` environment: the service is mounted at `/service`, its state at `/state`, and what it starts runs as
`skill-runner`, as in the stack's four.

### Puls's stack

Puls runs in a stack of its own too, but it lives in its own repository now,
[bosbevk/puls](https://github.com/bosbevk/puls), built on the framework's packages, and its compose file and images
are there.

### The framework's two sites

`src/site/docker/docker-compose.yml` runs the framework's two websites. The `site` service is louis-agent.dev on
`127.0.0.1:${SITE_PORT:-5080}`, built by `src/site/docker/Dockerfile`, and it keeps its logs and its saved data on the
host. The `framework` service is the framework's own site on `127.0.0.1:${FRAMEWORK_PORT:-5084}`, built by
`Dockerfile.framework`. Both run on the smaller ASP.NET image, since neither runs `dotnet` tools. Each keeps its audit
record in a named volume of its own, `site-audit` or `framework-audit`, mounted at `/audit` beside its logs, so a
site's program run on the PC, which writes the same logs folder, never shares that record's chain with its container. In Azure the
logs folder is a file share over SMB, which the record reports as an acknowledged flush only, never the full
guarantee, and each writer's claim on the share says so.

Both services keep their chats in a MongoDB beside them, the `sessions-mongo` service, in the one database, so
restarting a site doesn't end a visitor's conversation. It runs `mongo:7.0`, the same image CI tests the store on. It
has no port on the PC: only the two sites reach it, over the compose network, which is why it needs no password. Its data lives in the
`sessions-mongo` volume, so it survives the container being made again. A release that changes how a chat is stored
drops its two collections, as [the deploy guide](../guides/deploy-the-sites.md#a-release-that-changes-how-a-chat-is-stored) says.

### The starter's stack

`demos/starter/docker/docker-compose.yml` runs the starter with its accounts on, three services in all. `api` is the
starter's API on `127.0.0.1:${STARTER_PORT:-5102}`, the only port on your PC. `sql` is SQL Server 2025 Developer
edition, which keeps the people, and `mongo` is `mongo:7.0`, which keeps their chats. Both databases are reached only
on the compose network, each with a password of its own, and the API waits until both answer. The API's image runs on
the smaller ASP.NET image, since the starter names no pack, and whatever the agent starts runs as `skill-runner`.

What lasts is in named volumes: `accounts` and `chats` for the databases, `audit` for the API's audit record, and
`sign-in-keys` for the keys behind every sign-in, which only `api` mounts. The logs go to `demos/starter/logs/` on your
PC. Each service reads a secrets file of its own, which `settings.ps1` writes, and you start the stack through
`up.ps1`:

```bash
pwsh demos/starter/docker/up.ps1 up -d --build
```

The secrets and the first run are in [Setup](../SETUP.md#secrets).

### The dashboard

`demos/louis-agent/docker/docker-compose.observability.yml` starts the Aspire dashboard, once, beside the other
stacks. The starter's stack sends it nothing. The code-review stack and the two sites send their logs and traces to it
over OTLP on port 4317, and so do Rider's
runs when `OTEL_EXPORTER_OTLP_ENDPOINT` is set in the run's environment. Its page is at
`http://127.0.0.1:18888`. It keeps everything in memory, so a restart forgets it.

## In Azure

Two websites built on the framework run in Azure: louis-agent.dev, which sells websites with agents, and
framework.louis-agent.dev, which teaches the framework. Each is one Azure Container App that sleeps when nobody
visits. Puls isn't deployed: `mypuls.co.za` is a "coming soon" page on a free Static Web App.

A merge to `main` that changed more than files under `.claude` releases both sites through
`.github/workflows/deploy-sites.yml`, signed in by OpenID Connect with no password. It runs
`src/site/deploy/azure/deploy.ps1 release` once per app, louis-agent.dev first, so a failure in the second leaves the
site that sells released. Each release builds the app's image with the runner's Docker, pushes it to the registry and
updates the app as its next revision. Each name points at its app by DNS-only records in Cloudflare, with a managed
certificate.

Old images are cleared away by a workflow of their own, `.github/workflows/clean-up-images.yml`, after a merge's
release has succeeded, once it is switched on. It keeps the version online and the ten newest besides it, as
[Deploy the sites](../guides/deploy-the-sites.md#clearing-old-images-away) says.

| Where | What runs | Reaches |
|---|---|---|
| `rg-louis-agent-za`, `louis-agent-env` | `louis-agent-app`: louis-agent.dev's host on the image `src/site/docker/Dockerfile` builds, the public Orbi on the docs, leads and site packs | the vault with `louis-agent-app-identity`; its logs in `logs/` and its saved CV in `data/` on `louis-agent-workspace`; its chats in `louis-agent-chats`, a free DocumentDB cluster, once the vault holds its address; the model; `puls-insights` through the environment's OpenTelemetry agent |
| `rg-louis-agent-za`, `louis-agent-env` | `louis-agent-framework-app`: framework.louis-agent.dev's host on the image `Dockerfile.framework` builds, the framework Orbi on the docs and site packs | the vault with the same identity; its logs in `framework/logs/` on the same share; its chats in `louis-agent-chats`, the same database as louis-agent.dev's; the model; `puls-insights` |

The how-to is [Deploy the sites](../guides/deploy-the-sites.md), and the pictures of what runs where, a release, a
secret's path and a chat are in [the sites in Azure](deployment-in-azure.md), beside this page.

*Decided in:* FX122, [ADR 0095](../adr/0095-puls-runs-from-azure-and-nothing-points-at-the-pc.md), [ADR 0097](../adr/0097-puls-deploys-from-github-without-a-password.md).
