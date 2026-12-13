# Models

> **How-to.** Choose and switch the model: Claude, Ollama or an OpenAI-compatible server. **Elsewhere:** every other
> setting in [Setup](SETUP.md), why providers are swappable in [Architecture](architecture/05-building-block-view.md#provider-strategies).

The model is configuration only, no code changes. A program's `appsettings.json` lists its model **profiles** under
`Llm:Profiles`, each a provider, a model and where it runs, and `Llm:Profile` names the one the host runs. The coding
programs list three:

| Profile | Model |
|---|---|
| `anthropic` (default) | Claude Haiku 5.5; needs the profile's `ApiKey` in your user secrets |
| `ollama` | `llama3.1` on a local Ollama, free |
| `ollama-triage` | `qwen3:4b-instruct-2507-q4_K_M` on a local Ollama, for the triage team's sessions, free |
| `ollama-cloud` | `gpt-oss:120b` on Ollama's cloud, paid per token; needs the profile's `ApiKey` in your user secrets |

```bash
# in the program's appsettings.Development.json: "Llm": { "Profile": "ollama" }
# or for one run, from the shell, in the program's own folder
cd demos/louis-agent/hosts/LouisAgent.CodingCli
Llm__Profile=ollama dotnet run
```

The profiles are in git, since they hold no secret; a profile's key lives in your user secrets, as
`Llm:Profiles:anthropic:ApiKey`. A new profile is a new entry under `Llm:Profiles`, named in lowercase letters, digits
and dashes, with every setting of a profile written out.

Each profile also has an `Alias`, its model word, such as `haiku` or `qwen`, in the same plain letters, digits and
dashes. A model is chosen as a pair: the alias and the effort the profile runs at, such as `haiku at low`. So two
profiles may share an alias but never an alias and an effort, and a host with a missing or odd alias, or two profiles
on one pair, doesn't start and says which key or which two profiles.

| Provider | `Provider` | Needs |
|---|---|---|
| Anthropic Claude (default) | `anthropic` | The profile's `ApiKey` |
| Ollama (local) | `ollama` | `Endpoint` (the profiles use `http://host.docker.internal:11434`); the model pulled |
| Ollama's cloud | `ollama` | `Endpoint` `https://ollama.com` and the profile's `ApiKey`, an Ollama key |
| OpenAI-compatible (LM Studio, vLLM, …) | `openai-compatible` | `Endpoint` (e.g. `http://localhost:8000/v1`), `ApiKey` if the server wants one |

## Claude (recommended)

```json
"anthropic": { "Provider": "anthropic", "Model": "claude-haiku-5-5", "ApiKey": "" }
```

Claude Haiku 5.5 is the default: fast, the cheapest current Claude model ($0.10 / $0.50 per million input / output
tokens for prompts up to 100,000 tokens, 5× that above), and good at tool calling, which is what this agent does most.
It counts the same text as more tokens than Haiku 4.5 (+52% on the usage probe), and is still about 7.5× cheaper for
the same work. `claude-haiku-4-5-20251001` still works. Any current Claude model id works in a profile's `Model`
(Sonnet or Opus for harder work, at a higher price per token); check Anthropic's documentation (https://docs.claude.com)
for ids and pricing, and run `src/tools/LouisAgent.UsageProbe` before relying on a new model's usage numbers. A model
also needs its prices in `config/prices.json` (matched by longest prefix); until then the usage ledger records its
cost as unknown.

**Thinking.** A profile's `Thinking` (`off` / `low` / `medium` / `high`, empty for the provider's own: `medium` for
Anthropic, `off` for the others) sets how much the model reasons. Any other word, such as `none`, stops the host; the reasoning is streamed to Rider, the web app and the CLI. Thinking uses output tokens and adds a
short pause before the answer; use `low` for speed. Haiku 5.5 and other current models use adaptive thinking: they
decide per request whether to think at all, and `off` leaves the model's own default rather than turning thinking off.
Claude models before 4.6 (including Haiku 4.5) get a fixed thinking budget (2,048 / 4,096 / 8,192 tokens) instead.

**Prompt caching** (Anthropic, on by default; a profile's `Cache` set to `off` turns it off). Every request re-sends
the tools and system prompt (~48,000 tokens); with caching the API reads them at a tenth of the input price after the
first request, and each tool round reads the round before. On the demo it cut the input cost by 87%. Two markers: the
system prompt, whose lifetime is the profile's `CacheTtl` (`5m` default; `1h` when requests sharing it come 5–60
minutes apart, as in a chat with pauses), and the conversation, always 5 minutes. To choose the lifetime from your own
traffic: `dotnet run --project src/tools/LouisAgent.UsageProbe -- --cache-gaps logs/usage-YYYY-MM.jsonl`. A cache miss
raises no error; the ledger shows `cache_read: 0` (compare with [the F4 smoke run at `pre-cl10`](https://github.com/bosbevk/louis-agent/tree/pre-cl10/samples/smoke-f4-caching)).
Ollama and OpenAI-compatible endpoints get no markers. Haiku 5.5 caches from 512 tokens, Haiku 4.5 from 4,096.

**History must stay append-only on Haiku 5.5.** It rejects a request whose system prompt, tools or earlier messages
changed while thinking blocks are sent back (enforced for accounts created on or after 2026-08-31). Reloading skills or
approving an agent-built tool in the middle of a chat does that today: start a new chat afterwards (see the known
limitations).

**Output limit.** Each reply is capped at `Limits:Turns:OutputTokens`, 16,000 tokens by default (thinking included).
Large files are written in chunks; a reply that hits the limit mid tool call is handled (the call is not run and the
model continues).

**Workspace-scoped keys.** If the API returns "must include the anthropic-workspace-id header", set the profile's
`WorkspaceId` in your user secrets.

## Ollama (local)

Run models on your own machine; nothing leaves it. Run the `ollama` profile (`Llm__Profile=ollama`, or
`LLM_PROFILE=ollama` in compose's `config/.env`). Compose has an `ollama` service behind a compose profile, which pulls
the model compose names (`OLLAMA_MODEL`, `llama3.1` by default) on first start:

```bash
pwsh demos/louis-agent/docker/up.ps1 --profile ollama up -d ollama
```

The profiles' endpoint, `http://host.docker.internal:11434`, reaches the published port 11434 both from the host
(Docker Desktop adds the name to the hosts file) and from the agent containers, so `dotnet run` and Docker use the same
setting. With Ollama installed natively and no Docker Desktop, set the profile's `Endpoint` to
`http://localhost:11434` in the program's `appsettings.Development.json`.

**On a GPU,** start `ollama-nvidia` or `ollama-amd` instead (one Ollama at a time: they share port 11434 and the
models volume):

```bash
pwsh demos/louis-agent/docker/up.ps1 --profile ollama-nvidia up -d ollama-nvidia
pwsh demos/louis-agent/docker/up.ps1 --profile ollama-amd up -d ollama-amd
```

The NVIDIA one reserves the GPU in compose. It needs an NVIDIA driver, and Docker Desktop's WSL 2 backend passes the
card through. The AMD one uses the `ollama/ollama:rocm` image with `/dev/kfd` and `/dev/dri`, and works on Linux hosts
with ROCm only, because Docker Desktop on Windows doesn't pass AMD GPUs to containers.

Both are sized for a 4 GB card, with the work split between VRAM and RAM. They use a 32k-token context
(`OLLAMA_CONTEXT_LENGTH=32768`), which is above the agent's prompt of about 26k tokens, plus flash attention and an
8-bit KV cache (`OLLAMA_FLASH_ATTENTION=1`, `OLLAMA_KV_CACHE_TYPE=q8_0`), which halve the memory the context takes.
llama3.1 (8B, about 4.9 GB) and its context still don't fit in 4 GB, so Ollama runs part of the model on the CPU from
system RAM. That's slower than running it all on the GPU, but the prompt isn't cut.
`docker exec louis_ollama_nvidia ollama ps` shows the split in its PROCESSOR column.

### Native Ollama on Windows (AMD)

Docker Desktop doesn't pass an AMD card to a container, so Ollama in Docker on Windows runs on the CPU: minutes just to
read an agent's prompt. Install Ollama for Windows instead (it uses the card through ROCm); the containers reach it at
the same `http://host.docker.internal:11434`, so only the host changes. Set its memory once, as user variables, then
quit Ollama from the tray and start it again (Ollama reads them only at start):

```powershell
[Environment]::SetEnvironmentVariable('OLLAMA_CONTEXT_LENGTH', '32768', 'User')
[Environment]::SetEnvironmentVariable('OLLAMA_FLASH_ATTENTION', '1', 'User')
[Environment]::SetEnvironmentVariable('OLLAMA_KV_CACHE_TYPE', 'q8_0', 'User')
ollama pull qwen3:4b-instruct-2507-q4_K_M
ollama ps    # after a first `ollama run`: PROCESSOR 100% GPU, CONTEXT 32768
```

Measured on an RX 7600 (8 GB), 2026-10-16, `qwen3:4b-instruct-2507-q4_K_M`:

| Settings | Size in `ollama ps` | PROCESSOR |
|---|---|---|
| Ollama's default (4,096 tokens) | 3.2 GB | 100% GPU |
| 32,768 tokens, full-precision cache | 7.7 GB | 7%/93% CPU/GPU |
| 32,768 tokens, flash attention, `q8_0` cache | 5.3 GB (cache 2.4 GB) | 100% GPU |

Without the last two settings the context's cache alone is about 4.5 GB, and part of the model moves to the CPU.
Loaded, it writes about 55 tokens a second. A terminal opened before the install doesn't find `ollama`: open a new one.

### A local model for one session

An instance can run on Claude and still give one session a local model. Every profile its `Llm:Profiles` lists is
loaded at start, and a session picks one by its pair, the two words of `haiku at low`. A session opened with
`"model": "qwen", "effort": "off"` runs on the profile that has that pair, every other on `Llm:Profile`'s, and
`GET /v1/llm-profiles` lists the host's pairs with its own marked. Send both words or neither: half a pair, an effort
that isn't one of `off`, `low`, `medium` and `high`, or a pair the host doesn't have is refused, and the refusal lists
the pairs it does have. Each profile is whole on its own, so a local model never gets Claude's `Thinking`. A host that
names no `Llm:Profile` of its own offers no pairs, and a lookup agent's model, which `Agent:LookupLlms` names by
profile, then needs the host to name one.

Because the dearer model is a right of its own, only the operator's chat, opened with the API key, may leave the host's
default pair; [the API's design doc](projects/LouisAgent.Api.md#16-identities-and-the-open-door) says who
else may and where. A chat keeps the pair it opened on, so a chat stored on a pair the host has since dropped answers
as gone.

### An agent's own model

Another agent that is asked gets its model from one of two places. The agent's own voice file may name it in its
header, as `metadata.model: haiku` and `metadata.effort: low`, the same two words, and an ask runs it there. Or the ask
names a pair itself, which wins over the file, so the asker can run one agent on a dearer model once. With neither,
asking an agent of this host is refused, listing the pairs the host has. A host checks every pair its voices name when
it starts, and stops, naming the file, if one isn't a pair it runs. Where two models are being measured against each
other, an eval run names the pair it plays on in the same way; see [Run an eval](guides/run-an-eval.md).

**Tool calling decides how useful a local model is.** The agent works by calling tools, so pick a model whose
Ollama page lists tool support (for example `llama3.1`, `qwen3`, `mistral`). Models known to reject tools, or to answer
with tool-call JSON as plain text, run **without tools** automatically — chat and analysis only:

| Prefix | Why |
|---|---|
| `llama2`, `codellama`, `deepseek-r1`, `deepseek-coder` | Reject tool definitions |
| `qwen2` (including `qwen2.5-coder`) | Writes tool calls as text instead of calling them |

Override the guess with the profile's `SupportsTools`, `true` or `false`. Without tools the agent says plainly that it
can't act, rather than pretending.

Local models are slower than Claude and need memory roughly in line with their size (a 7–8B model fits in about
8 GB of VRAM; larger ones need more). The first request after start is slow while the model loads. `Thinking` is off
for Ollama unless you set it.

**Today the prompt doesn't fit.** Ollama's context window was 2,048 tokens on the version measured here (newer Ollama
picks 4k, 32k or 256k by available memory) and the agent sends ~26,000+
(system prompt and tools); Ollama keeps the start and drops the rest without an error. Local models therefore run on
a fragment of their instructions. [F15](features/F15-model-limits.md) sends the window to Ollama (`num_ctx`), so the
default stops mattering, and [F13](features/F13-local-models.md) fits every request into it.

### Fewer words for a small model

A small local model follows a long prompt worse than Claude does. An identity can give it fewer or plainer words
without touching what Claude reads: beside a voice or a skill, write a file named for the model, such as
`voice.qwen3.5-4b.md` for `qwen3.5:4b` or `skills/writing/SKILL.qwen3.5.md` for every size of `qwen3.5`. The engine
looks for the exact model's file first, then the family's, then reads the base file, and a skill's file may say
`load: left-out` to drop that skill for the model. The name is the model's own, lower-cased, without anything up to
its last `/` (`hf.co/someone/`), with `:` and any character a file name can't hold made `-`, and never two `-` in a
row. So a file is named for the model's name as a file name holds it, not for the model itself: `qwen3.5:4b` and a
model called `qwen3.5-4b` read the same files. A model's file names the level and the toolsets its base names, and
the host refuses one that breaks the rules when it starts. Each engine's log says which model it was built for and
the two names it looks for, or that no model was named and every prompt is its base file. How it works is in [core's design doc](projects/LouisAgent.Core.md#12-prompts-and-skills).

## Ollama's cloud

Ollama also runs open models on its own servers, so you can use one without a GPU or Ollama installed. You pay per
token from credits on your ollama.com account, so the balance on its dashboard must be above zero. It's the same
`ollama` provider as a local model: point a profile's `Endpoint` at `https://ollama.com` and give it an Ollama API
key as its `ApiKey`, and every call carries the key as `Authorization: Bearer`. A profile with no key sends none, as
a local Ollama wants. The model is a name from Ollama's cloud list (`https://ollama.com/api/tags`), such as
`gpt-oss:120b`, without the `-cloud` ending a signed-in local Ollama uses.

The coding programs' `appsettings.json` hold such a profile, `ollama-cloud`, on `gpt-oss:120b` with its `ApiKey`
empty. The key itself never goes in a file of the repository. Put it in your user secrets, and run
`settings.ps1` so the compose stack's `secrets.env` carries it too:

```bash
dotnet user-secrets set "Llm:Profiles:ollama-cloud:ApiKey" "your Ollama key" --id louis-agent
pwsh demos/louis-agent/docker/settings.ps1
```

Then run the profile: `Llm__Profile=ollama-cloud dotnet run`, or `LLM_PROFILE=ollama-cloud` in compose's
`config/.env`.

Ollama's cloud models take tools when they were trained for them, but not structured outputs
([Ollama's cloud docs](https://docs.ollama.com/cloud)).

## OpenAI-compatible servers

Add a profile for the server under `Llm:Profiles`, in the program's `appsettings.json` or its development file:

```json
"local-server": {
  "Provider": "openai-compatible",
  "Model": "your-model-name",
  "Endpoint": "http://localhost:8000/v1"
}
```

Its `ApiKey`, if the server needs one, goes in your user secrets. It works with anything that speaks the OpenAI Chat
Completions API. Tool calling depends on the server and model.

## Switching models

1. Name the profile in `Llm:Profile`: the program's `appsettings.Development.json` for a local run, `LLM_PROFILE` in
   compose's `config/.env` for the containers, and a new key in your user secrets (then `docker/settings.ps1` for the
   containers).
2. Restart what you use:
   - Rider: start a **New Chat** (each chat starts a fresh container with the new settings).
   - Web app / API: `pwsh demos/louis-agent/docker/up.ps1 up -d api`
   - CLI: just run it again.
3. Check the startup line in the logs (`logs/agent-*.log`):
   `[INFO] LLM: anthropic:claude-haiku-5-5 (...); tools=on; thinking=medium`

## Troubleshooting

- **"The profile's ApiKey … is required for provider 'anthropic'"** — set `Llm:Profiles:anthropic:ApiKey` in your user
  secrets.
- **"adaptive thinking is not supported on this model"** — shouldn't happen for known models; set the profile's
  `Thinking` to `off` and report the model id.
- **Ollama "model not found"** — pull it: `docker exec louis_ollama ollama pull <model>` (or restart the ollama
  service, which pulls `OLLAMA_MODEL`).
- **Ollama connection refused** — the service only runs with `--profile ollama`; check
  `curl http://host.docker.internal:11434/api/tags` from the host. Inside Docker `localhost` is the container itself.
- **`Llm:Profile` names a profile the file doesn't list** — the host stops at start, naming it; fix the name or add
  the profile.
- **"This agent has reached its usage limit"** — the account behind the model ran out: a spend limit set in the
  Anthropic Console, the tier's monthly cap, or billing. Raise it in the Console; the message says when it lifts on
  its own. A busy moment is asked again by itself, up to the profile's `MaxRetries` (two by default), before any words.
- **The agent talks about tools instead of using them** — the model can't call tools well; switch model or check
  `tools=on` in the startup line.

---
[Docs index](README.md) · Previous: [Setup](SETUP.md) · Next: [How a turn works](architecture/06-runtime-view.md)
