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
says what each one is. The containers' secrets sit apart, in `secrets/secrets.env`, which `docker/settings.ps1` writes
from your user secrets and git ignores. It has a folder of its own so that every container that mounts the repo can
be given that folder empty, and the agent never reads a key there. For the same reason `config/` holds only what git
holds, plus your `.env`, which compose reads and which names no secret. The script deletes the `secrets.env` it wrote
there before, by that name and no other, and stops, naming the file, while anything else git doesn't hold is there,
an older `.env.secrets` or `.env.mongo` say. Move `.env.secrets` into your store with `settings.ps1 -Import`, which
deletes it once every value is in, set any other secret in the store by hand and delete its file, and add to git a
file that holds none. Your `.env` stays because compose reads it, and a child of the agent can read it too, so it
holds settings only, never a secret: a name in it that says key, secret, token or password stops the script.

| File | In git | Purpose |
|---|---|---|
| `.env` | ❌ git-ignored | What compose fills into its file: the repositories folder, the model profile, the ports |
| `.env.example` | ✅ tracked | Template for `.env`, with explanations |
| `prices.json`, `rates.json` | ✅ tracked | Model prices and fallback exchange rates; the site keeps a copy, held equal by a test |
| `departments.yaml` | ✅ tracked | The triage workflow's departments: each its repository, its error log and where its people read a case |
| `rider/rider-acp.example.json` | ✅ tracked | Rider agent-server entry for the ACP server (replace `C:\path\to`) |
| `rider/rider-mcp-servers.example.json` | ✅ tracked | MCP client entry for the MCP server (replace `C:\path\to`) |

## First run

Put your keys in the store once: the model's key, a key of your own that a client sends to the API, and that same
key again for the terminal, Rider's agent and the MCP server, which ask the API for every skill in a local run.

```bash
dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" "your key" --id louis-agent
dotnet user-secrets set "Api:ApiKey" "a key of your own" --id louis-agent
dotnet user-secrets set "Agent:SkillAuthorityApiKey" "the same key as Api:ApiKey" --id louis-agent
```

Then copy compose's values, and point `REPOSITORIES_PATH` in `.env` at the folder that holds your repositories (for
example `C:\Users\you\RiderProjects`). Compose mounts it at `/repositories`, and hands the ACP server the same pair as
`Acp:MountMappings`, so Rider's paths resolve in the container. Pick the model profile with `LLM_PROFILE` too.

```bash
cp demos/louis-agent/config/.env.example demos/louis-agent/config/.env
pwsh demos/louis-agent/docker/settings.ps1     # writes secrets/secrets.env from your store
docker compose -f demos/louis-agent/docker/docker-compose.yml --env-file demos/louis-agent/config/.env up -d --build api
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
| `REPOSITORIES_PATH` | Host folder mounted at `/repositories` in the containers, and the ACP server's mount mapping |
| `LLM_PROFILE` | The model profile each program runs, `Llm:Profile`: `anthropic` (the default), `ollama` or `ollama-triage` |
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
