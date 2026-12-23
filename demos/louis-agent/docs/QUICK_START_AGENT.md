# Louis Agent: Quick Start

> **Tutorial.** Start the web app, Puls, Rider or the CLI and try your first prompts. **Elsewhere:** every setting in
> [Setup](../../../src/docs/SETUP.md), choosing a model in [Models](../../../src/docs/MODELS.md), how it works in [Architecture](../../../src/docs/architecture/README.md).

Louis Agent is an AI agent that works on your repository with real tools: it reads, searches and edits files, runs git,
`dotnet`, Python, PowerShell and bash, and searches the web. You see its thinking and every tool call as it works.

![Quick start: start the web app, Puls, Rider or the CLI, try a first prompt, read what it did and what it cost](diagrams/QUICK_START_AGENT.svg)

Set up the coding agent first ([its setup](SETUP.md)): at least the model's key in your user-secrets store,
`Llm:Profiles:anthropic:ApiKey` under the id `louis-agent`, and `secrets.env` written from it by
`demos/louis-agent/docker/settings.ps1` into the folder `config/.env` names as `SECRETS_FOLDER`, outside every
repository.

## Ways to talk to it

### Web app

```bash
pwsh demos/louis-agent/docker/up.ps1 up -d --build api
```

Open **http://127.0.0.1:5082**.

The web app has a view for each job, and a theme switch:

| View | What you do there |
|---|---|
| **Chats** | Answers stream with collapsible thinking, tool cards (click for input and result) and highlighted code. 📎 attaches text files. Enter sends, Shift+Enter is a new line, **Stop** ends a reply. |
| **Files** | Browse the repo, open a file, **Ask agent to review**. |
| **Changes** | See what changed, open a diff, tick files to **Stage**, **Unstage** or **Discard**, write a message and **Commit**, or **Review all** with the agent. Pushing stays with you. |
| **Branches** | See every branch and all commits, open a commit or a branch to read its diff, **Merge** a branch into the checked-out one, and delete merged branches. |
| **Theme** | Pick *Glass* (what a first visit gets), *Flat* or the app's own *Retro*, each light or dark. |

### Puls (the general assistant, in Afrikaans)

Puls lives in a repository of its own, [bosbevk/puls](https://github.com/bosbevk/puls), built on this framework's
packages. Its README says how to start it.

### Rider

Add the agent server from `demos/louis-agent/config/rider/rider-acp.example.json` in Rider's AI Assistant settings, then pick **Louis Agent** in
the AI chat. Attach files with the paperclip; the agent reads them. Each new chat starts a fresh container.

### CLI

From the program's own folder, where it finds its settings:

```bash
cd demos/louis-agent/hosts/LouisAgent.CodingCli
dotnet run                          # interactive; Ctrl+C stops a reply, 'exit' quits
dotnet run -- "Your prompt here"    # one-shot
```

### HTTP API

See [How the agents and endpoints talk](../../../src/docs/AGENT_COMMUNICATION.md#the-http-api-louis-agentapi): create a session, then POST messages and read the event stream.

## Example prompts

**Code and files**
```
Review src/hosts/LouisAgent.Api/Endpoints/Git/GitBranchesEndpoints.cs for bugs, most important first
Find all TODO comments in the codebase
Add XML doc comments to the public methods in WorkspaceFileTools.cs
```

**Build and test**
```
Build the solution and fix any compile errors
Run the tests in src/tests/engine/LouisAgent.Core.Tests and explain any failures
```

**Git**
```
What changed since the last commit?
Create a branch feature/email-notifications and commit the current changes with a good message
```

**Research**
```
Search the web for the latest Microsoft.Extensions.AI release notes and summarise what's new
```

## Reading what it did

Every tool call is visible: as a card in the web app and Rider, as a `> Tool args` line and a `done:` line in the CLI,
and in the logs:

```
[INFO] LLM: anthropic:claude-haiku-5-5 (endpoint=default, apiKey=set); tools=on; thinking=medium
[TOOL] -> GetCurrentBranch({})
[TOOL] <- GetCurrentBranch: main
```

Container logs are kept in `demos/louis-agent/logs/` (`agent-{host}-{time}-{process}.log`), plus `oversized-tool-results.jsonl` and
`truncated-tool-calls.jsonl` when a tool returned too much or a reply ran out of room.

## Skills the agent makes

The agent can write its own small skills: a script with a description and an example call. It keeps one only when that
example runs cleanly. A new skill is a draft, and no chat can use it until you answer. These are the commands for that:

```
/skills                  list the waiting drafts and the approved skills
/skills <Name>           read a waiting draft whole
/approve <Name> <Hash>   give it to every chat
/reject <Name>           delete it
```

The hash is the short code `/skills` shows for the version waiting, so you approve only what you read. If the draft
changed since, the approval is refused. The web app also shows a card for a new draft, with buttons to approve it for
every chat, keep it for that chat only, or reject it.

Type `/help` to list everything you can type, and `/tools` to see what the agent can do and which of its tools wait for
your yes. If you mistype a command you're told which one it looks like. These
commands work in the CLI, Rider and the web app, and are never sent to the model. The API owns the skills, so in the CLI
and Rider the skill commands need it running. More in [Add a skill](../../../src/docs/guides/add-a-skill.md).

## What it costs

Every answer says what it used: a line in the CLI, a quiet line under the answer in the web app (with the chat's total
above the message box), and in Rider when `Agent:UsageInChat` is `true`. The CLI writes it on the screen in a colour
chat, and to stderr in a plain chat or for a single prompt:

```
turn: 3 requests · 28k tokens (26k cached) · $0.006 · session $0.04
```

Costs are shown in your PC's currency once `Agent:HostCulture` is set (run
`dotnet run --project src/tools/LouisAgent.UsageProbe -- --host-culture` once; it prints the line to add to each
program's `appsettings.Development.json`): `R0.11`, with the rate and the dollars
charged in `/usage`; the web app's sidebar can pick another currency. `/usage` gives the session's totals by purpose and
by token kind. Local models are priced at $0; a model missing from
`demos/louis-agent/config/prices.json` shows "price unknown". Every request is also in the usage ledger, `usage-YYYY-MM.jsonl` in the folder `Agent:LogDirectory` names:
`demos/louis-agent/logs/`, in a container and in a run from Rider alike. With no folder set, no usage is kept and the
line isn't shown.

## Tips

1. **Be specific** — "Review GitBranchesEndpoints.cs for path-handling bugs" beats "check my code".
2. **Review before keeping** — after the agent edits files, use the web app's **Changes** tab to read the diffs and
   stage only what you want.
3. **Big outputs** — ask for a file path or a filter ("diff of just AgentEngine.cs"); huge tool output gets summarised.
4. **One task per prompt** works better than several unrelated ones.

## Troubleshooting

- **"The profile's ApiKey (Llm:Profiles:<profile>:ApiKey, a secret) is required"** — set the key in the store
  (`dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" "your key" --id louis-agent`), run
  `demos/louis-agent/docker/settings.ps1`, and recreate the container with `up -d`.
- **The web app says the API needs a key** — enter the API's key, `Api:ApiKey` in your store, in the sidebar's API
  key field.
- **Committing from the web app fails with an identity error** — set `GIT_AUTHOR_NAME`, `GIT_AUTHOR_EMAIL`,
  `GIT_COMMITTER_NAME` and `GIT_COMMITTER_EMAIL` in the store under those names (git reads them, no setting does),
  run `settings.ps1`, and recreate the api container.
- **A Rider chat behaves like old code** — start a **New Chat**; existing chats keep their container until closed.

---
[Docs index](../../../src/docs/README.md) · Previous: [Project README](../../../README.md) · Next: [Setup](../../../src/docs/SETUP.md)
