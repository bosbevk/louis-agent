# Common errors

> **How-to.** Fix the errors you're most likely to meet, by the message you see. **Elsewhere:** every fix's symptom
> and cause in the [fixes table](../fixes/README.md); the known limitations in the
> [work log](../work-log.md#known-limitations).

![Common errors, in five groups: keys and start-up, the model, skills and bash, prices and the web, the build](diagrams/common-errors.svg)

Find the message you got in the left column. A setting named here is a key of the program's `appsettings.json`, and a
secret is set in your user secrets, `dotnet user-secrets set "<key>" "<value>" --id <store>` ([Setup](../SETUP.md)).

| You see | What it means | Fix |
|---|---|---|
| "The profile's ApiKey (Llm:Profiles:<profile>:ApiKey, a secret) is required for provider 'anthropic'" | The host has no key for the model | Set `Llm:Profiles:anthropic:ApiKey` in your user secrets; for a container, run its `docker/settings.ps1` and recreate it |
| "Api:ApiKey is required: set it in the host's user secrets or its key vault, or set Api:Auth to Off …", or the same for `Mcp:ApiKey` from the MCP server over HTTP | The host fails closed: with no key, it refuses to serve ([FX18](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/fixes/FX18-auth-fails-closed.md)) | Set the key, or set `Api:Auth` (or `Mcp:Auth`) to `off` in the program's development settings on a machine whose ports stay on `127.0.0.1`. Then recreate the containers with `up -d`, since `restart` keeps the old environment |
| "prompt is too long" | Something put a huge result into the history | Look in `logs/oversized-tool-results.jsonl` for what it was |
| "adaptive thinking is not supported on this model" | A Claude model older than 4.6 that our list of thinking-budget models doesn't name | Add its prefix to `ThinkingBudgetModelPrefixes` in `LouisAgent.Core.Anthropic`'s `ThinkingBudget` |
| Skill not found | `UseSkill` answers with the skills it may use instead | Check that the session has the `skills` toolset, that the skill's folder is in `demos/louis-agent/skills/` (a draft, in `drafts/`, is only its own chat's), that its folder name and its `SKILL.md`'s `name` match exactly, and, for one you dropped in by hand, that `ReloadSkills` has run since |
| "fatal: ambiguous argument 'origin\main;.claude\skills\…'" from `git show origin/main:<path>` in Git Bash on Windows | Git Bash rewrote the argument as a list of Windows paths before git saw it | Set `MSYS_NO_PATHCONV=1` for that command, as `MSYS_NO_PATHCONV=1 git show origin/main:<path>` |
| bash not found on Windows | No bash was found | Install Git for Windows, or set `Agent:Scripts:BashPath` to `bash.exe`. WSL's bash is never used |
| 400 "Invalid `signature` in `thinking` block … bound to a different conversation" | The system prompt or the tool list changed under earlier thinking. Since [FX4](../fixes/README.md) a chat keeps the ones it started with, and a resumed chat whose turns, any of them, were sent other tools strips or drops the stale thinking, so this means something edited a request after the engine built it | Find what changed the request: a middleware or adapter that rewrites the tools or the system prompt |
| "Price table …" stopping start-up: not valid, empty, a negative price, or a bad `long_prompt.above_tokens` | The price table can't be used | Fix `config/prices.json`, or the table `Agent:PricesFile` or `Agent:PricesUrl` points at. Every model needs all five prices, and none may be negative |
| "No price table: Agent:PricesFile is unset …" or "No price table at …" | There is no price table, so costs are recorded as unknown | Set `Agent:PricesFile` to a table, such as the demo's `config/prices.json`, to price them |
| "…'s robots.txt disallows reading …", "…'s robots.txt couldn't be read …" or "… says no to AI readers …" | The site or the page said no to automated readers, or its `robots.txt` was down. Every fetch and browser visit obeys that ([ADR 0068](../adr/0068-every-fetch-obeys-robots-txt.md)) | Nothing to fix: that page isn't read. A replay that ends in "couldn't be read" is an old recording with no `robots.txt` in it |
| "Model '…' isn't pulled into Ollama" from the usage probe, or a 404 from Ollama | Ollama doesn't have that model | `docker exec louis_ollama ollama pull <model>` |
| "Neither Agent:AuditDirectory nor Agent:LogDirectory names a folder and the program gives no audit sink of its own …" stopping start-up | Every tool call is recorded before it runs, and with no folder there is nowhere to record one, so the host won't start rather than start with every tool refused | Set `Agent:AuditDirectory` to the record's folder, or `Agent:LogDirectory`, whose `audit/` folder then holds it. A program that keeps its record elsewhere gives the builder a sink of its own |
| "The audit record can't be kept in …: … is a link, so the record would be written wherever it leads …" stopping start-up | The audit folder, or a folder above it, is a symbolic link, a junction or another reparse point, so the record would land wherever it points | Name a real folder with no link on the way to it in `Agent:AuditDirectory`, or take the link away |
| "The audit record at … went back: this process wrote it up to line …, and its end is now line …" | While the host ran, the record's folder was moved aside, cut or replaced, so its end is below a line this process wrote. Every tool is refused until the host starts again | Find what changed the folder and put the record back as it was. Then restart the host |
| "Recovery ended no call: whether the writer of … lives is unknown, as writer-….lock can't be looked at" stopping start-up | A call another process started was never ended, and the lock file that says whether that process still runs is missing or can't be opened, often in an `audit/` folder copied or edited by hand. Recovery won't guess, so it writes nothing | Find what the call named did, and check its state. Then put back the folder as it was written, with its lock files, or move the record aside and start a new one |
| "The audit record at … wasn't written: …/append.lock stayed taken by another writer for …" | Another process writing the same `audit/` folder held its lock longer than `Limits:Host:AuditLockTimeout` (30 seconds), often one paused in a debugger. At start the host stops; in a call the model reads that the audit is unavailable. Nothing was written, so the record isn't broken | Let the other process go on, or stop it, and try again. Raise `Limits:Host:AuditLockTimeout` only if a writer is slow on purpose |
| "The last line of audit-….jsonl isn't a whole audit line, so nothing is appended after it" | That file's last line was changed or cut by something other than a write cut off part way, so the record won't add to it | Don't edit the record by hand. Put the file back from a copy, or move the folder aside and start a new record, keeping the old one to read |
| Razor errors, such as RZ1021, in `.razor` files your change didn't touch | The code is fine. The compiler servers that `dotnet build` leaves running in the background are holding an old state. Why they go stale isn't known | Run `dotnet build-server shutdown`, then build again. It stops the MSBuild, Razor and C# compiler servers, and `--razor` stops only Razor's ([dotnet build-server](https://learn.microsoft.com/dotnet/core/tools/dotnet-build-server)) |

## The thinking error when you test by hand

The 400 about a thinking block's signature comes when what a chat was sent changes under it: a model that thinks checks
its earlier thinking against the tools and the system prompt it was sent with. So an open chat keeps the tools it
started with. `CreateSkill`, `/approve`, `/reject` and a skill reload change nothing it was sent: a new skill is
reached through `UseSkill`, and an approval reaches the chat as a note on its next message. A chat brought back after
a release whose tools moved has its earlier thinking taken out before it goes on. If you meet the 400 all the same,
start a new chat, and keep the chat's id for the log.

---
[Guides](README.md) · [Docs index](../README.md)
