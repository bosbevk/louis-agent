# Claude's instructions

This folder holds what Claude Code reads to work in this repo. This page says how it is laid out. It is for a
person who wants to change an instruction, and for Claude when it needs to find one. By Claude Code's docs, this
page is not one that Claude Code loads by itself.

## Three layers, by when each is needed

An instruction costs room in Claude's context on every turn it is loaded. So each one is loaded only when it is
needed, and the ones that must never be missed are loaded always.

![Three layers: what is always loaded, what loads with a kind of file, and what loads for a job](../src/docs/diagrams/claude-instructions-layers.svg)

| Layer | Files | When Claude Code loads it |
|---|---|---|
| Always | `src/docs/CLAUDE.md`, which the root `CLAUDE.md` imports. `rules/design-rules.md` and `rules/repo-map.md`, which have no `paths`. | Every session, whole |
| With a kind of file | `rules/csharp.md`, `rules/csharp-summaries.md`, `rules/csharp-locks.md`, `rules/razor.md`, `rules/css.md`, `rules/docs.md`, `rules/prompts.md`, `rules/tests.md`, `rules/hosts-and-web.md`, each with `paths`. Core's own `CLAUDE.md`, in its folder. | When a matching file, or a file in that folder, is read or edited |
| For a job | `skills/{name}/SKILL.md` | Its description is always in view. Its body loads when Claude judges the job matches, or when someone types `/name`. |
| For a reviewer | `agents/code-reviewer.md`, `agents/boundary-reviewer.md` and `agents/plan-reviewer.md`, each a subagent that pins Opus 5.5 at high, preloads its review skill whole, runs in a temporary Git worktree of its own, and may use only Read, Grep, Glob, Bash, WebFetch, WebSearch and Rider's eight read tools (`get_file_problems`, `lint_files`, `search_symbol`, `get_symbol_info`, `search_text`, `search_regex`, `findTests`, `get_project_problems`): `disallowedTools` takes Write and Edit away, and it has no agent of its own, no other MCP tool and no edit tool. It checks out the exact commit its brief names (the plan reviewer the code commit, and it reads the plan at the planning commit its brief names in bosbevk/louis-planning, with `git show` or `gh api`, checking nothing out there), is told to write no file, and replies with its report, which the session that started it saves. It keeps Bash, though: Claude Code refuses git aimed at the main checkout from its worktree, but on native Windows no sandbox stops a shell write outside the worktree by an absolute path (FX384). Rider's tools answer for the main checkout, not its worktree | When a thread starts the agent for a review; its skill is its procedure, and it reviews directly. `/tasks` shows the effort it was given, since its own account of it is not reliable |
| For an investigation | `agents/investigator.md`, a subagent that names no model or effort of its own: the session that starts it passes both, picked by the finding's difficulty as `put-a-finding` says, and it hands back uninvestigated a brief that doesn't say them. It preloads `investigate-a-finding` whole, and may use only Read, Grep, Glob, Bash, WebFetch, WebSearch and Rider's eight read tools, with Write and Edit taken away. It runs in the main checkout, not a worktree, since a worktree starts from the default branch and would miss the branch and a plan not yet committed; it is told never to change that checkout, to spend no money, and to put a probe only in the scratchpad its brief names. Its Bash is no OS boundary on native Windows, as the reviewers' isn't (FX384) | When a session hands a finding to be investigated as a subagent; its skill is its procedure, and its reply is the whole answer |
| For a plan | `agents/planner.md`, a subagent that pins Opus 5.5 at high, preloads `plan-a-feature` whole, and may read, write and edit files, run Bash, read the web and use Rider's eight read tools, with no GitHub write tool and no agent of its own. It runs in the main checkout and writes the plan and its pictures' JSON only where its brief says; it is told never to commit, to spend no money, and to stop with no plan written when it meets a choice the brief doesn't settle | When a session hands it a plan. It hands back its findings, which the session has investigated and puts to Louis before resuming it with his picks, or the plan, which the session checks, sends back, or commits to the planning repository itself |
| For a step's code | `agents/implementer.md`, a subagent that preloads `do-a-step` whole and names no model or effort of its own: the session that starts it passes both for every step, picked by the step's difficulty as `src/docs/CLAUDE.md` says, and the agent hands back unbuilt a brief that doesn't say them, since it would otherwise run on the session's own model. It may read, write and edit files, run Bash and PowerShell, read the web, and use Rider's eight read tools with its formatter, rename, safe delete, namespace move and build. It runs in the main checkout, for the same reason the investigator does, while that session waits; it is told never to commit, stage, switch or push, to spend no money, to spawn no agent, and to stop and hand back a choice the plan doesn't settle | When a session hands it one step; its skill is its procedure, and its reply lists the files changed, the test failing and then passing, and what it stopped on, for the session to check before the step is shown |

Two rules follow from the first three rows.

1. **A hard stop is never in a skill.** A skill's body loads on Claude's judgement, so what must hold on every turn,
   such as "never push without Louis's word", stays in `CLAUDE.md`.
2. **A skill puts its must-dos first.** When a long session is compacted, Claude Code puts back the first 5,000
   tokens of each skill it used, newest first, and 25,000 in all. So an older skill can be dropped whole, and is
   loaded again when its job comes back.

A rule a program can check is held by a hook as well, since a hook runs whether or not a skill loaded. Two are in
`hooks/`, named in `settings.json`: `set-the-author.sh` runs when a session starts and makes Louis the author
where none is set or Claude is, and `refuse-claude-lines.sh` runs before every shell command and refuses a commit
as Claude, or a commit or a pull request with a line that names Claude other than a commit's co-author line.

If a guard ever breaks and refuses even the main session's calls, there are three ways back. The first is to open
`settings.json` in Rider and take that guard's entry out, which Claude Code reloads at once. The second is to set
`"disableAllHooks": true` in `settings.local.json`, which outranks the project's file. The third, for one session
only, is to start it with `claude --settings '{"disableAllHooks": true}'`. Either switch turns off every hook, the
commit guard too, so it comes out again as soon as the guard is fixed. After each Claude Code update, rerun the
live checks of the guards, one allowed call and one refused call each, since a guard depends on what Claude Code
puts in a hook's input.

## One step, and what is loaded when

![One step of a feature: the always-loaded files are there from the start, a rules file arrives with the first file touched, and a skill with each job](../src/docs/diagrams/claude-instructions-one-step.svg)

## What loads with a kind of file

| File | Loads for | Holds |
|---|---|---|
| [src/engine/LouisAgent.Core/CLAUDE.md](../src/engine/LouisAgent.Core/CLAUDE.md) | `src/engine/LouisAgent.Core/` | Adding a C# tool or a toolset, the project layout, messages and logging, changing the LLM |
| `rules/csharp.md` | `**/*.cs` | The how of every C# rule: conditionals, endpoints, records, enums, size, formatting |
| `rules/csharp-summaries.md` | `**/*.cs` | How a summary is written, with its examples |
| `rules/csharp-locks.md` | `**/*.cs` | A lock guards synchronous work only; a SemaphoreSlim when the guarded work awaits |
| `rules/tests.md` | `src/tests/**`, `packs/tests/**`, `demos/*/tests/**` | What every test is, which tests run when, the golden files |
| `rules/razor.md` | `**/*.razor`, `**/*.razor.cs` | Markup only, split by a hundred lines, the live results |
| `rules/css.md` | `**/*.css`, `**/*.scss` | 200 lines of rules a file, `app.css` the import list in cascade order, the byte-checked move |
| `rules/prompts.md` | the prompt folders' markdown (`**/agents/**/*.md`, subagents inside it, `toolsets/`, `shared/`), `**/*ToolMessage.cs` | No name or date in a text the model reads, a prompt's header, the golden files |
| `rules/docs.md` | `**/*.md` | One type per doc, the plan and fix-doc lifecycle, write-ups, English, plain words, the 200-line rule |
| `rules/hosts-and-web.md` | `src/hosts/**`, `src/web/**`, `src/site/**`, `packs/web/**`, `demos/*/hosts/**`, `demos/*/web/**` | A host's own texts, a web app's folders, a page and its components, running a host from Rider |

## The skills

The main session uses [specialist routing](skills/route-specialist-work/SKILL.md) to assign domain
work. Claude reads `.claude/agents` and Codex uses matching roles in `.codex/agents`. Only the main
session dispatches. A specialist returns a scoped result and the coordinator checks it before integration.

The skills are grouped by the order the work runs. A group is a heading in this table and in `CLAUDE.md`'s, not
a folder: Claude Code finds a skill only as `skills/{name}/SKILL.md`. A file beside a `SKILL.md` is the skill's
own: its test jobs in `tests.md`, or detail it reads only when needed, as `answer-a-message` keeps `questions.md`.

| Group | Skill | Its job |
|---|---|---|
| Plan | `plan-a-feature` | A plan is written, changed or finished |
| Plan | `review-a-plan` | A plan is reviewed, proofread or checked for what it misses |
| Plan | `put-a-finding` | A choice comes up that the plan or the brief doesn't settle |
| Plan | `investigate-a-finding` | Louis brings a finding, often Rider's options, to investigate and recommend |
| Build | `do-a-step` | A step starts |
| Build | `finish-a-step` | A step's test passes, and it is to be shown and committed |
| Build | `fix-a-bug` | Something broke, and a fix starts |
| Build | `finish-a-feature` | The last step of a feature or a cleanup |
| Ship | `review-the-code` | Code, a commit, a branch or a pull request is reviewed, and before every merge |
| Ship | `review-a-boundary` | A change touches a boundary (a tool, a process, an image, a mount, a host, a key, an approval, a fetch), beside the code review |
| Ship | `ship-it` | A commit, a push or a merge |
| Ship | `open-a-pull-request` | A pull request is opened, or its body written |
| Write | `write-the-docs` | A doc, a guide, a README, an ADR or a write-up is written or rewritten (the technical writer) |
| Write | `write-the-framework` | A framework doc or page is checked against the code, or a framework page changes (the framework writer) |
| Write | `write-a-prompt` | A prompt our agents read is written or changed: a voice, an agent's skill, the principles |
| Write | `describe-a-tool` | A tool's words are written or changed: its description, its parameters', its line in a toolset skill, its answers |
| Write | `draw-a-diagram` | A picture in the docs is added or changed |
| Site and brand | `research-the-market` | A slogan, a heading, positioning or a brand audit is asked for, or copy is to be written |
| Site and brand | `design-a-page` | A page or a section is planned, reordered or redesigned, always on our framework |
| Site and brand | `design-a-graphic` | A mark, a card, an image, a mockup or a palette is made or changed |
| Site and brand | `write-the-copy` | Words a visitor reads on a site are written or changed, the framework's pages aside (the story and web writer) |
| Site and brand | `check-a-page` | Something a visitor sees changed, or was deployed |
| Site and brand | `review-a-design` | A built site's or a theme's design, look and feel is reviewed |
| Site and brand | `get-a-page-found` | A page's or a site's SEO is checked, a page is aimed at a search, or a Search Console report comes back |
| Sell | `check-a-product-idea` | A product idea is checked for whether it is worth building, or buyers' answers about one come back |
| Sell | `plan-the-marketing` | How a product is sold, advertised or launched is planned, or a campaign's numbers come back |
| Sell | `answer-a-message` | A customer or a prospect sent a message, and a reply is drafted |
| Sell | `make-a-product-video` | A product video is made, redone or given sound |
| Hardware | `buy-the-hardware` | A build's parts are listed and priced at South African shops, or a part's price, stock or fit is asked |
| Hardware | `design-a-printed-part` | A housing, a bracket or a mount is designed to be 3D printed, or a printed part does not fit |
| Plan | `route-specialist-work` | Assign substantive work to the right specialist |
| Plan | `design-a-system` | Define boundaries, requirements and ownership |
| Plan | `plan-verification` | Choose evidence for a requirement or failure case |
| Maintain | `write-a-skill` | A skill is written or changed |

## Changing an instruction

- **Where it goes.** Must it hold on every turn? `src/docs/CLAUDE.md`. Is it how one kind of file is written? That
  kind's rules file. Is it a procedure for a job? Its skill.
- **What holds it.** Every file here is at most 200 lines (`ClaudeMdSizeTests`). Every skill has a name and a
  description, and `CLAUDE.md` names exactly the skills there are (`SkillFilesTests`). Every file here is in the
  solution (`SolutionLayoutTests`).
- **A new file is picked up by a session that is already open.** A new skill's description joins the
  session's list of skills, and a new rules file loads with the next matching file. A skill with `paths`
  shows only once a matching file is worked on.
