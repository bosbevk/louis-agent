# config/: what the coding agent's programs read as files

> **Reference.** What each file here is and which are yours to fill. **Elsewhere:** every setting and where it is read
> from in [Setup](../docs/SETUP.md); the model in [Models](../../../src/docs/MODELS.md).

A program's settings aren't here. Each program's `appsettings.json` names every setting it reads, at its default,
and its `appsettings.Development.json` and `appsettings.Docker.json` hold what a local run and a container change; the
model profiles, anthropic, ollama and ollama-triage, are listed there too. The secrets live in your user-secrets store
`louis-agent`, outside the repository, which every coding program shares:

```bash
dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" "your key" --id louis-agent
dotnet user-secrets set "Api:ApiKey" "a key of your own" --id louis-agent
dotnet user-secrets set "Agent:SkillAuthorityApiKey" "the same key as Api:ApiKey" --id louis-agent
```

The last one is how the terminal, Rider's agent and the MCP server reach the skills in a local run. The API alone
owns them, in `louis-agent-data/skills` beside your clone of the repository, outside every program's workspace, and
the other three ask it at its local address with this key, so give it the same value as the API's own.

This folder holds what the programs read as files, and what compose reads. The containers' secrets are not here, and
not anywhere in the repository. `../docker/settings.ps1` writes them from your store into `secrets.env`, in the folder
your `.env` names as `SECRETS_FOLDER`. That folder must be an absolute path outside this clone, outside
`REPOSITORIES_PATH` and outside any git work tree, since the agent's containers mount the repo and the repositories
and can read whatever lies there; the script refuses any other, and makes the folder when it's missing (on Linux, for
you alone). Start the stack with `../docker/up.ps1`, which checks the folder the same way, hands it to compose, and
refuses to start while a file named like a secret (`.env.secrets`, say) lies where the agent could read it.

| File | In git | What it is |
|---|---|---|
| `.env.example` → `.env` | template / yours | What compose fills into its file when it starts the stack: the secrets folder, the repositories folder, the model profile, the ports |
| `prices.json`, `rates.json` | tracked | The model price table (dated by `as_of`) and the fallback exchange rates |
| `departments.yaml` | tracked | The triage team's departments |
| `rider/` | tracked | Templates for Rider's agent-server (ACP) and MCP-client entries; replace `C:\path\to` |

```bash
cp demos/louis-agent/config/.env.example demos/louis-agent/config/.env
pwsh demos/louis-agent/docker/settings.ps1     # after any change to the store
```

The stacks that run here are in [docker/](../docker/README.md).
