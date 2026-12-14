# Get started

> **How-to.** Build and run the agent on your own machine for the first time: the keys, the build, the tests, the CLI,
> and the Docker stack. **Elsewhere:** what each setting means in [Setup](../SETUP.md); the models in
> [MODELS.md](../MODELS.md); the hosts in their [design docs](../projects/README.md).

![Your first run: the settings, the build and test, and the CLI, then the coding agent's Docker stack](diagrams/get-started.svg)

You need the .NET 11 SDK. Everything below runs from the repo's root folder.

## Build and run the coding agent

![The four steps: your keys in your user secrets, build and test, start the CLI, turn on the commit template](diagrams/get-started-flow.svg)

1. **Put your keys in your user secrets**, the store `louis-agent` that the coding agent's programs share: the model's
   key, a key of your own that a client sends to the API, and that same key again, with which the other programs
   ask the API for the skills it owns. Every other setting is already in each program's `appsettings.json`, at its
   default. In Development each program keeps its audit record in a `louis-agent-audit` folder beside your clone,
   made on its first start, since a host won't start with that record inside the workspace the agent can change.

   ```bash
   dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" "your key" --id louis-agent
   dotnet user-secrets set "Api:ApiKey" "a key of your own" --id louis-agent
   dotnet user-secrets set "Agent:SkillAuthorityApiKey" "the same key as Api:ApiKey" --id louis-agent
   ```

2. **Build the solution, and run core's tests:**

   ```bash
   dotnet build louis-agent-solution.sln
   dotnet test src/tests/engine/LouisAgent.Core.Tests
   ```

3. **Start the interactive CLI** from its own folder, as Rider does, so it finds its `appsettings.json`. Its launch
   profile runs it as Development, which reads the store:

   ```bash
   cd demos/louis-agent/hosts/LouisAgent.CodingCli
   dotnet run
   ```

   Started from anywhere else, it stops at once and names the folder it looked in.

4. **Turn on the commit template**, so `git commit` shows you the shape a commit message takes:

   ```bash
   git config commit.template .gitmessage
   ```

## Run the Docker stacks

The coding agent's web app and API answer on `http://127.0.0.1:5082`. Compose reads two files the demo keeps out of
git. The first is `config/.env`, copied from `.env.example`, with what compose fills in: the folder of your
secrets, `SECRETS_FOLDER`, the folder of your repositories, `REPOSITORIES_PATH`, and the model profile. The second is
`secrets.env`, which `settings.ps1` writes from your store into that secrets folder, an absolute path you pick outside
every repository, since the agent's containers can read whatever lies in one. The stack starts through `up.ps1`,
which checks that folder and hands it to compose:

```bash
cp demos/louis-agent/config/.env.example demos/louis-agent/config/.env
pwsh demos/louis-agent/docker/settings.ps1
pwsh demos/louis-agent/docker/up.ps1 up -d --build api
```

Always pass `--env-file demos/{demo}/config/.env`, because compose needs it for `REPOSITORIES_PATH`. When you change a
key in the store, run `settings.ps1` again and recreate the containers with `up -d`. A `restart` keeps the old
environment, so the new key never arrives.

## When something goes wrong

If something refuses to start, [Common errors](common-errors.md) lists the messages and their fixes. For the logs and
the usage ledger, see [Debug and logs](debug-and-logs.md).

---
[Guides](README.md) · [Docs index](../README.md)
