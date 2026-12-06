# Setup: the coding agent

> **Reference.** The coding agent's own files, first run and settings. **Elsewhere:** how a host loads settings, and every
> setting the code reads, in the framework's [Configuration](../../../src/docs/SETUP.md); what each file here is in
> [config/](../config/README.md); a first run in the [Quick start](QUICK_START_AGENT.md).

![The coding agent's setup: its config files, a first run, debugging in Rider, and the settings only its stack and the orchestrator read](diagrams/SETUP.svg)

The coding agent's programs, the API, the CLI, the ACP server and the MCP server, each read their settings the way
every host of the framework does. A program's own `appsettings.json` names every setting it reads, at its default.
Its `appsettings.Development.json` holds what a run from Rider changes, and its `appsettings.Docker.json` what a
container changes. The keys, the model's and the API's own, are never in a file of the repository: they live in your
user-secrets store, `louis-agent`, which all four programs share.

This doc walks a first run, then running from Rider, then the few settings only this demo has.

## Files

The demo's `config/` folder holds what the programs read as files, and what compose reads. [Its README](../config/README.md)
says what each one is. The containers' secrets sit apart, in `secrets.env`, which `docker/settings.ps1` writes from
your user secrets into the folder your `.env` names as `SECRETS_FOLDER`. That folder is outside the repository,
outside `REPOSITORIES_PATH` and outside any git work tree, since the containers mount the repo and your repositories,
and the agent must never read a key there; the script refuses any other folder. For the same reason `config/` holds
only what git holds, plus your `.env`, which compose reads. The script deletes the `secrets.env` it wrote there
before, by that name and no other, and stops, naming the file, while anything else git doesn't hold is there, an
older `.env.secrets` or `.env.mongo` say. Move `.env.secrets` into your store with `settings.ps1 -Import`, which
deletes it once every value is in, set any other secret in the store by hand and delete its file, and add to git a
file that holds none.

Your `.env` stays because compose reads it, and a child of the agent can read it too, so it holds only
`SECRETS_FOLDER` and what the compose file reads, the names `docker compose config --variables` lists. Any other
name stops the script and the stack's start, named, its value never shown: a secret, a connection string such as
`MONGO_URL`, a salt, or an old setting a program now reads from its own `appsettings`. A setting goes in the
program's `appsettings`, and a secret in your store.

The script also asks Docker what every container mounts, a stopped one too, since a restart policy can start it
again, and refuses a `SECRETS_FOLDER` under any of those folders, whatever `.env` says `REPOSITORIES_PATH` is, since
the container could read the file the moment it lands. So Docker must be running when you run it: with no `docker` on
the `PATH`, or one that can't list its containers, the script stops rather than guess that nothing runs. A folder a
container mounts is a bind's source, and the folder behind a volume when one backs it: compose's named bind mount, a
`local` volume made with `o: bind` and a `device`, mounts that folder as surely as a bind does. A volume Docker keeps
for itself, one kept in memory and an image mount have no folder of yours behind them, so they pass; on a Linux host a
plain volume's own folder is compared too. Anything the script can't compare, a volume of another driver or of a
disk or a network share, a pipe, and on Windows a WSL share or the Docker socket's Linux path, stops it, naming what
it found: remove that container, then run the script again. It takes the folder only as a plain path, `C:\…` on
Windows or `/…` elsewhere, never a device path such as `\\?\C:\…` or a share such as `\\localhost\C$\…`, which could
name a mounted folder another way.

You start the stack through `docker/up.ps1`, never `docker compose` straight. It checks the folder the same way and
hands it to compose as `STACK_SECRETS_FOLDER`, a name no file sets, so compose started any other way stops. It takes
no compose file, env file or project folder of yours, and runs only the commands a stack needs, each with only the
options that reach nothing of yours. While a file named like a secret lies in the clone or under `REPOSITORIES_PATH`,
a file git holds, a link to one or a folder it can't read too, it names each and lets only commands that start
nothing through, `build` among them while none of it is in the clone. Its [README](../docker/README.md) has the
lists.

| File | In git | Purpose |
|---|---|---|
| `.env` | ❌ git-ignored | What compose fills into its file: the repositories folder, the model profile, the ports |
| `.env.example` | ✅ tracked | Template for `.env`, with explanations |
| `prices.json`, `rates.json` | ✅ tracked | Model prices and fallback exchange rates; the site keeps a copy, held equal by a test |
| `departments.yaml` | ✅ tracked | The triage workflow's departments: each its repository, its error log and where its people read a case |
| `rider/rider-acp.example.json` | ✅ tracked | Rider agent-server entry for the ACP server, started by `pwsh` through `docker/up.ps1` (replace `C:\path\to`) |
| `rider/rider-mcp-servers.example.json` | ✅ tracked | MCP client entry for the MCP server, started by `pwsh` through `docker/up.ps1` (replace `C:\path\to`) |

## First run

Put your keys in the store once: the model's key, a key of your own that a client sends to the API, and that same
key again for the terminal, Rider's agent and the MCP server, which ask the API for every skill in a local run.

```bash
dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" "your key" --id louis-agent
dotnet user-secrets set "Api:ApiKey" "a key of your own" --id louis-agent
dotnet user-secrets set "Agent:SkillAuthorityApiKey" "the same key as Api:ApiKey" --id louis-agent
```

Then copy compose's values, set `SECRETS_FOLDER` in `.env` to a folder of your own outside every repository (for
example `C:\Users\you\.louis-agent\code-review-secrets`), and point `REPOSITORIES_PATH` at the folder that holds your
repositories (for example `C:\Users\you\RiderProjects`). Compose mounts it at `/repositories`, and hands the ACP
server the same pair as `Acp:MountMappings`, so Rider's paths resolve in the container. Pick the model profile with
`LLM_PROFILE` too.

```bash
cp demos/louis-agent/config/.env.example demos/louis-agent/config/.env
pwsh demos/louis-agent/docker/settings.ps1     # writes secrets.env into SECRETS_FOLDER from your store
pwsh demos/louis-agent/docker/up.ps1 up -d --build api
```

Run `settings.ps1` again after any change to the store, and recreate the container with `up -d`: `restart` keeps the
old environment.

What the stack keeps stays in this demo, git-ignored: `demos/louis-agent/logs/` (run logs and the usage ledger) and
`demos/louis-agent/data/` (what an orchestrator run leaves).

## Debugging in Rider

Each program's launch profile names its environment, Development, so it reads its `appsettings.Development.json`,
and with it the store; the MCP server's two profiles, `mcp-http` and `mcp-stdio`, also set its transport. The API's `api` profile listens on port 5081, and the MCP server's `mcp-http` on 5091; the
CLI's and the ACP server's profiles need no port. A setting the container is given is in the development file too, so
a debug run sees what the container sees. Which web app the API serves is the build's choice.

## The coding agent's own settings

These are compose's own, read only by this stack's compose file from `config/.env`. No program reads them: compose
turns each into the setting a program binds.

| Value | Meaning |
|---|---|
| `SECRETS_FOLDER` | Absolute host folder `settings.ps1` writes `secrets.env` into and compose reads it from; outside the clone, `REPOSITORIES_PATH` and any git work tree |
| `REPOSITORIES_PATH` | Host folder mounted at `/repositories` in the containers, and the ACP server's mount mapping |
| `LLM_PROFILE` | The model profile each program runs, `Llm:Profile`: `anthropic` (the default), `ollama` or `ollama-triage` |
| `ANTHROPIC_MODEL` | The API's `anthropic` profile model, `Llm:Profiles:anthropic:Model`: `claude-haiku-5-5` by default; set it in the shell before `up.ps1 up -d api`, such as `claude-opus-5-5`, to run the API and the triage roles it asks on another model, and clear it to go back |
| `ANTHROPIC_THINKING` | How hard the API's `anthropic` profile thinks, `Llm:Profiles:anthropic:Thinking`: empty by default, which is medium; set it in the shell before `up.ps1 up -d api` to `low`, `medium`, `high` or `off`, for a run at another effort, and clear it to go back |
| `API_PORT` | Host port for the API and web app (default `5082`, always bound to `127.0.0.1`; the framework's site has 5080) |
| `MCP_TRANSPORT`, `MCP_PORT` | How the MCP server talks, `Mcp:Transport` (`stdio` by default, or `http`), and its port then (default `5090`) |
| `AGENT_PEER_SELF` | The peer the triage manager asks, `Agent:AgentPeers:self`: the API itself by default |
| `OLLAMA_MODEL` | The model the Ollama containers pull on first start (default `llama3.1`) |

The orchestrator reads its own `Orchestrator` section ([its doc](projects/LouisAgent.Orchestrator.md)). It has no
settings file: its launch profile sets the API's address and where it keeps its state, and its key comes from the
`louis-agent` store.

| Setting | Meaning |
|---|---|
| `Orchestrator:ServiceRoot` | The watched service's repository; required |
| `Orchestrator:Service`, `Orchestrator:ServiceProject` | The service's name, which picks its runbook folder (default `order-service`), and its project inside the repository (default `src/OrderService`) |
| `Orchestrator:LouisAgentUrl`, `Orchestrator:LouisAgentApiKey` | The coding agent's API the fixes are asked of (default `http://127.0.0.1:5081`) and its key, a secret; none sends none |
| `Orchestrator:StateDirectory`, `Orchestrator:CommsLog` | Where it keeps what it has handled (default `logs/orchestrator/{service}`), and another file for the conversation log (default `agent-comms.md` there) |
| `Orchestrator:PollInterval` | How long it waits between looks at the error log (default `00:00:15`) |

---
[Docs index](README.md) · Related: [Configuration](../../../src/docs/SETUP.md) · [Quick start](QUICK_START_AGENT.md)
