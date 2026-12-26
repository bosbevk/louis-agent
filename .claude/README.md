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
| For a reviewer | `agents/code-reviewer.md`, `agents/boundary-reviewer.md` and `agents/plan-reviewer.md`, each a subagent that pins Opus 5.5 at high, preloads its review skill whole, runs in a temporary Git worktree of its own, and may use only Read, Grep, Glob, Bash, WebFetch, WebSearch and Rider's eight read tools (`get_file_problems`, `lint_files`, `search_symbol`, `get_symbol_info`, `search_text`, `search_regex`, `findTests`, `get_project_problems`): `disallowedTools` takes Write and Edit away, and it has no agent of its own, no other MCP tool and no edit tool. It checks out the exact commit its brief names (the plan reviewer the code commit, and it reads the plan at the planning commit its brief names in bosbevk/louis-planning, with `git show` or `gh api`, checking nothing out there), is told to write no file, and replies with its report, which the session that started it saves. It keeps Bash, and three guards hold it beside its worktree. It is started with neither a model nor an effort, so its pin holds. The model guard asks Louis before a start on Fable, and the reviewer effort guard refuses each of its calls unless it runs at effort high, which catches `CLAUDE_CODE_EFFORT_LEVEL` set inside the run. The read-only guard lets its Bash run only reading programs and git that reads, with a narrow list beside: exactly `git fetch origin main`; `git checkout --detach` and a full hash, from its own worktree under `.claude/worktrees/`; `dotnet build` and `dotnet test` with only the options that narrow or quieten them; `dotnet format --verify-no-changes`; `docker ps` and `docker volume ls`. The git guard refuses any other git that changes state, and a merge through `gh`, and Claude Code refuses git aimed at the main checkout from its worktree. The guards narrow FX384, that on native Windows no sandbox stops a shell write outside the worktree by an absolute path, but don't close it: `dotnet test` still runs code. Rider's tools answer for the main checkout, not its worktree | When a thread starts the agent for a review; its skill is its procedure, and it reviews directly |
| For an investigation | `agents/investigator.md`, a subagent that names no model or effort of its own: the session that starts it passes both, picked by the finding's difficulty as `put-a-finding` says, and it hands back uninvestigated a brief that doesn't say them. The model guard asks Louis before a start on Fable. It preloads `investigate-a-finding` whole, and may use only Read, Grep, Glob, Bash, WebFetch, WebSearch and Rider's eight read tools, with Write and Edit taken away. It runs in the main checkout, not a worktree, since a worktree starts from the default branch and would miss the branch and a plan not yet committed; it is told never to change that checkout, to spend no money, and to download only into the scratchpad its brief names. The read-only guard holds its Bash to reading: reading programs and git that reads, exactly `git fetch origin main`, `gh` commands that only view, `dotnet build` and `dotnet test` with only the options that narrow or quieten them, `dotnet format --verify-no-changes`, `docker ps` and `docker volume ls`. No interpreter runs and no container starts, so a probe goes in its reply, with its command, for the session to run. The git guard refuses any other git that changes state. As with the reviewers, the guards narrow FX384 but don't close it: on native Windows no sandbox stops a shell write, and `dotnet test` still runs code | When a session hands a finding to be investigated as a subagent; its skill is its procedure, and its reply is the whole answer |
| For a plan | `agents/product-manager.md`, a subagent that names no model or effort of its own: the session that starts it passes both, and a whole plan runs on Opus at high. It preloads `plan-a-feature` and `investigate-a-finding` whole, and may read, write and edit files, run Bash, read the web and use Rider's eight read tools, with no GitHub write tool and no agent of its own. It assembles the parts each craft's owner drafts, as `plan-a-feature`'s *Who writes which part* says, and writes the rest itself. It runs in the main checkout and reads the code there, but the path guard lets it write only in the planning clone's `louis-agent/docs/`, the plan and its pictures' JSON, and in the session's scratchpad. It is told never to commit, which the git guard refuses, to spend no money, and to stop with no plan written when it meets a choice the brief doesn't settle | When a session hands it a plan, or a finding about one. It hands back its findings, which the session has investigated and takes the recommended option for (a card to Louis only where `put-a-finding` says) before resuming it with the picks, or the plan, which the session checks, sends back, or commits to the planning repository itself |
| For a step | The builders, one for each craft, each a subagent that writes only its craft's files ([ADR 0145](../src/docs/adr/0145-each-craft-builds-its-own-files.md)): `agents/software-engineer.md` the code with its tests, the projects' design docs, the guards and CI; `agents/frontend-engineer.md` the Razor, the styles, `wwwroot` and a page's words; `agents/ai-engineer.md` the prompts our own agents read, the evals and their recordings; and `agents/technical-writer.md` the docs, the skills, the rules and the agents. None names a model or an effort of its own: the session that starts one passes both for every step, picked by how hard the step is, as [route-specialist-work](skills/route-specialist-work/SKILL.md#which-model-and-effort-each-start-gives) says. Each preloads the skills of its craft, `do-a-step` among them for all but the technical writer, and may read, write and edit files, run Bash and read the web. The software engineer also has PowerShell, `Monitor`, and Rider's eight read tools with its formatter, rename, safe delete, namespace move and build; the frontend engineer has Rider's two inspections and its formatter. Each runs in the checkout its brief names, the main checkout unless the brief gives a worktree, while that session waits. The path guard holds its writes to its craft's paths, and the git guard refuses its commit, stage, switch or push. It is told to spend no money, to spawn no agent, and to stop and hand back a choice the brief doesn't settle | When a session hands it one step of its craft, or a finding in it; its skill is its procedure, and its reply lists the files changed, the checks it ran (for code, the test failing and then passing) and what it stopped on, for the session to check before the step is shown |

Two rules follow from the first three rows.

1. **A hard stop is never in a skill.** A skill's body loads on Claude's judgement, so what must hold on every turn,
   such as "never push without Louis's word", stays in `CLAUDE.md`.
2. **A skill puts its must-dos first.** When a long session is compacted, Claude Code puts back the first 5,000
   tokens of each skill it used, newest first, and 25,000 in all. So an older skill can be dropped whole, and is
   loaded again when its job comes back.

A rule a program can check is held by a hook as well, since a hook runs whether or not a skill loaded or an agent
read its instructions. The hooks are in `hooks/`, named in `settings.json`. Two keep the commits Louis's:
`set-the-author.sh` runs when a session starts and makes Louis the author where none is set or Claude is, and
`refuse-claude-lines.sh` runs before every shell command and refuses a commit as Claude, or a commit or a pull
request with a line that names Claude other than a commit's co-author line.

The other five are guards, and they hold each agent to its job
([ADR 0145](../src/docs/adr/0145-each-craft-builds-its-own-files.md)). `model-guard.sh` runs before an agent starts:
it lets a builder, a read-only owner, the investigator or a reviewer start only with no isolation or in a worktree,
refuses a start it can't read, and asks Louis before a start on Fable. It doesn't judge any other pick of model or
effort, which is [route-specialist-work's rule](skills/route-specialist-work/SKILL.md#which-model-and-effort-each-start-gives).
`reviewer-effort-guard.sh` runs before every call and refuses a reviewer's call that doesn't run at effort high.
`read-only-guard.sh` lets the investigator, the three reviewers and the four read-only owners run only commands that
read, with a narrow list beside them. `git-guard.sh` refuses every subagent's git that changes state and a merge
through `gh`. It also refuses a command that names the settings files, a hooks folder, a guard's script, git's config
or `.gitconfig`, for every agent but the software engineer, who alone changes a guard.
`path-guard.sh` holds each builder's writes to its own craft's files. Each guard lets a call it doesn't judge through
at its first check: the model guard a start of an agent it doesn't list, the other four every call of the main
session's own. Each blocks the call when it fails to run (`onFailure: "block"`), and each has its suite beside it,
`test-{its name}.sh`, which CI runs on Linux and on Windows.
They run only where Claude Code runs them on Louis's machine, so a cloud thread or Codex is held by the instructions
alone.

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
| Ship | `review-the-code` | Code, a commit, a branch or a pull request is reviewed, and before a merge but a small fix's |
| Ship | `review-a-boundary` | A change touches a boundary (a tool, a process, an image, a mount, a host, a key, sign-in, money, an approval, a fetch, a visitor's reach), instead of the code review |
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
