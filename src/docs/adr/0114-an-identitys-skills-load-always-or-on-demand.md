# ADR 0114: An identity's skills load always or on demand

**Status:** Accepted (2026-11-10, F129) · Amended by [0121](0121-every-part-of-the-web-is-ready-for-an-agent.md)
(2026-11-12, F127.7: a focus skill per part of a site) · Amended 2026-12-09 (F197: a prompt file per model)

## Context

The guide's voice (`agent/louis-agent-guide/voice.md`) had grown to 296 lines: who Louis is and how he answers, and
beside it the map of the docs and of the site's pages, sent with every message whether a visitor asked about them or
not. Every identity had the same shape: one voice file, all of it in every prompt. Louis picked, of three ways to
split it (all always, all on demand, or both), **both**, with the skills beside the voice in
`prompts/agent/{identity}/skills/`, and asked whether loading on demand is the usual practice. It is:

- **Progressive disclosure** is how Anthropic's Agent Skills work: a skill's name and description are always in the
  prompt, short enough to say when it applies, and its body is read only when a task needs it
  ([Equipping agents for the real world with Agent Skills](https://www.anthropic.com/engineering/equipping-agents-for-the-real-world-with-agent-skills)).
- **Context is a budget**, and the guide on context engineering recommends a hybrid: what every turn needs up front,
  the rest fetched just in time through a tool, as Claude Code keeps `CLAUDE.md` up front and reads other files when
  it needs them ([Effective context engineering for AI agents](https://www.anthropic.com/engineering/effective-context-engineering-for-ai-agents)).
- In code it is Fowler's **Lazy Load** (PoEAA), which `PromptCatalog` already uses for the files themselves.

## Decision

- **An identity's skills are files in `prompts/agent/{identity}/skills/`**, each with the front matter every prompt
  has (ADR 0063) and `metadata.load`: `always` or `on-demand`, parsed once into the `SkillLoad` enum.
- **An always skill goes in the prompt after the voice**, before the toolset guides: what the agent needs on every
  turn (who it is, how it answers).
- **An on-demand skill is listed by name (`{identity}/{skill}`) and description**, and the model reads its body with
  `ReadSkill`, the engine's own tool: reference material a question needs now and then (a docs map, a page map, a
  price list). A session gets the tool only when its identity has such a skill, holding only that identity's, so no
  other session is told of it and, in a host of several identities, none reads another's.
- **What the model must know exists stays in.** It reads a skill only when it thinks of it, so when the point is to
  act on a thing (a page to open), a short index of those things loads always and only the detail is on demand.
- **The description says when to read it.** It is the only part the model sees until it asks, so a vague one means the
  skill is never read.
- **A focus skill per part of a site** (amended 2026-11-12, F127.7, ADR 0121): where an identity leads differently by
  the part of the site the visitor is on, each part's rules are an on-demand skill, `focus-{part}`, and the voice says
  to read it when the page block names that part, the first time and whenever it changes. The part comes from the site
  (`Focuses(…)` on its areas), so the agent never guesses it, and only the part in use costs tokens.

- **A prompt file may have a file per model beside it** (amended 2026-12-09, F197, Louis's picks: "id rather have
  SKILL.{model}.md", "and voice.{model}.md", "yes with fallback"). An identity's voice or skill, its subagents' and
  lookup agents' voices included, may have variants named `{stem}.{key}.md`. The engine's model gives an exact key (lower case, the part after the last `/`,
  each `:` and each character outside `[a-z0-9._-]` made `-`: `qwen3.5:4b` is `qwen3.5-4b`) and a family key (the
  part before the first `:`, `qwen3.5`), and each file is looked up exact, then family, then the base. A variant
  replaces its base's text; it names the level and the toolsets its base names, since it stands in for that file and
  a session opens with the base's toolsets, and only a
  skill's variant may say `load: left-out`, so that model neither has the skill in the prompt nor can read it. Core's
  principles and every toolset's guide, core's or a pack's, have none, so core names no model (ADR 0027) and a pack's
  guide reads alike for every model. A variant needs its base, and is never a mode; the host refuses at start a
  variant that breaks any of these. It is chosen when the engine is built and holds for the session
  (ADR 0008). The reason: a small model follows fewer instructions better (IFScale, arXiv 2507.11538; ManyIFEval,
  arXiv 2509.21051), while the prompt a larger model already passes its evals on must stay as it is, so a model no
  variant names reads exactly the base files.

## Consequences

- The prompt every message carries shrinks by what the on-demand skills hold; a question that needs one costs one more
  tool call and its round trip.
- Whether the model reads a skill when it should is measured, not assumed: F129's live check asked the same six
  questions before and after the split. With both of the guide's maps on demand it stopped opening the framework's
  pages, which is where the index rule above comes from; with the index it opens them again, and its fixed prefix is
  about 14% smaller (7,667 tokens against 8,909). An eval can hold it later.
- A new identity starts with its voice alone and splits off a skill when the voice grows; the voice stays the mode
  (`RoleCatalog` reads only `agent/{identity}/*.md` as modes, never `skills/`).
- The skills stay plain markdown with the Agent Skills spec's header, so an identity's skills can be handed to another
  agent that reads that format (ADR 0028).

## Links

- [ADR 0017: skill files follow the levels](0017-skills-by-level.md)
- [ADR 0018: the built-in prompts are embedded](0018-built-in-prompts-embedded.md)
- [ADR 0028: packs stay convertible to MCP](0028-packs-stay-convertible-to-mcp.md)
- [ADR 0063: a prompt says what it is](0063-a-prompt-says-what-it-is.md)
- [ADR 0080: a tool when it improves the prompt](0080-a-tool-when-it-improves-the-prompt.md)
- F129 in the work log
