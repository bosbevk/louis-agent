# F197 A prompt file per model

> **Plan.** How a voice or a skill gets a file of its own per model, so a small model can be given fewer or plainer
> words while the prompt Claude reads stays byte for byte the same.

![F197 overview](diagrams/F197-model-prompt-variants-overview.svg)

## Context

Running the louis-agent.dev guide on a small local model, `qwen3.5:4b`, showed what the prompt Haiku follows asks
too much of it: it lists `Offer`'s choices in its answer above the buttons, answers once in plain text and again in
`Offer`, and runs long. Louis, 2026-12-09: "the prompt we have works on haiku so I do not want to change it", then
"a small model should get less not more rules? more will make it perform worse", "or just change of works", "id rather
have SKILL.{model}.md", "and voice.{model}.md", "yes with fallback", and on the card: plan, and amend ADR 0114. Then
"implement it".

**What was looked up** (the investigator's report, 2026-12-09, read at `origin/main` 5921452a6):

- Aider keys its settings per exact model name, with ordered prefix rules in `models.py`; Continue gives a model entry
  its own `chatOptions.baseSystemMessage`; Codex keeps a whole instructions file per model slug and falls back to
  `prompt.md`; Cline (v3.30.0) gives local models a compact `xs` prompt chosen by a setting.
- IFScale (arXiv 2507.11538) and ManyIFEval (arXiv 2509.21051): instruction following drops as instructions grow.
- Our code: the prompt is principles, the voice, the always skills by path, then the toolset guides
  (`SkillLoader.Load`); the header reader refuses an unknown key (`PromptHeaders.Known`); `IdentitySkills` takes only a
  folder's `SKILL.md`; `RoleCatalog.Modes` would list `voice-en.x.md` as a mode; a session's model is fixed when it
  opens (`SessionLlm`, `ProfileKey`); the loader does not know the model today.

**Not confirmed:** no measurement of `qwen3.5:4b` on a shorter prompt exists yet; the guide's own variant files and
their live run are the follow-up that measures it.

## Design

A prompt file in an identity or a pack may have variants beside it named `{stem}.{key}.md`: `voice.qwen3.5-4b.md`,
`skills/writing/SKILL.qwen3.5.md`. When an engine is built, its model's name gives two keys: the exact one (lower
case, the part after the last `/`, every `:` and every character outside `[a-z0-9._-]` made `-`) and the family one
(the part before the first `:`). Each prompt file is looked up exact, then family, then the base. A variant replaces
its base whole, header included, and a skill's variant may say `load: left-out`, so that model neither has it in the
prompt nor can read it. Core's principles and toolset guides have no variants. A variant without a base stops the
host when it starts, and a variant is never a mode.

A model no variant names resolves to the base files on the same path as today, so Claude's prompt is unchanged; the
guide's recorded evals, keyed on the system prompt's hash, replay to prove it.

Left out: the interface, architecture, communication and objects pictures, since no host, container or call changes
and the one new type is a small value the loader asks.

| Type | Folder | Namespace | Step |
|---|---|---|---|
| `PromptVariant` (new) | `Prompting/Variants/` | `LouisAgent.Core.Prompting.Variants` | 2 |
| `PromptHeaders.NameFor`, `PromptCatalog.Read` | `Prompting/Headers/` | `LouisAgent.Core.Prompting.Headers` | 2 |
| `RoleCatalog.Modes` | `Prompting/Roles/` | `LouisAgent.Core.Prompting.Roles` | 2 |
| `SkillLoad.LeftOut` | `Prompting/Headers/` | `LouisAgent.Core.Prompting.Headers` | 3 |
| `IdentitySkills.Of` | `Prompting/Headers/Identities/` | `LouisAgent.Core.Prompting.Headers.Identities` | 3 |
| `SkillLoader.Load`, `SkillsOf` | `Hosting/Prompts/` | `LouisAgent.Core.Hosting.Prompts` | 3 |
| `SessionLlm.Model`, `AgentEngineFactoryParts.ModelName`, `ProfileEngineBuilder` | `Hosting/` | `LouisAgent.Core.Hosting.*` | 4 |
| `PromptVariantTests`, `SkillLoaderVariantTests` and the test identity's variant files | core's tests | mirrors the source | 2 to 4 |

**What is reused:** `PromptCatalog` (every file read and checked at start), `SkillFileSource`, the `SkillLoad` enum
and `SettingChoice`, the existing replay recordings as the byte check. No package.

## Steps

1. **The plan**, and ADR 0114 amended with the rule.
2. **A model's keys and a variant's file.** `PromptVariant.For(model)` and its path lookup; a variant's header names
   its base; a variant without a base refuses; a variant is not a mode. Tests first.
3. **Reworded or left out.** `load: left-out`; an identity's skills and the role file resolved through the variant in
   `SkillLoader`. Tests first, on the test identity's variant files.
4. **The engine passes its model**, the session's profile or the host's, to the loader and to `ReadSkill`; the
   design doc, MODELS.md and the catalogue row. Test first.

| Work | Model and effort | Why |
|---|---|---|
| The code and tests | Opus 5.5, medium | Small, well-bounded core changes |
| The code review | Opus 5.5, high | The repo's rule for every review |

## Verification

Core's whole test project, the guide's eval replay (free, every recording hits), and the full suite before the pull
request. A live `qwen3.5:4b` run of the guide with its own variants is the follow-up, on Louis's go.

**Done when:** a model named by a variant reads it, every other model reads exactly what it read before, a skill can be
left out for one model, and the docs say how.

## Concepts

Context engineering for a model's size: the same agent, its instructions sized to the model that reads them (GOAL.md,
skill 7, context engineering).

## Waiting for you

Nothing waits.

## Your answers

- 2026-12-09: "a small model should get less not more rules"; "id rather have SKILL.{model}.md"; "and
  voice.{model}.md"; "yes with fallback"; Plan + amend ADR 0114; "implement it".

## Approved during the build

---
[Docs index](../README.md) · Related: [ADR 0114](../adr/0114-an-identitys-skills-load-always-or-on-demand.md)
