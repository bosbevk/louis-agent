---
name: write-a-skill
description: Writes a new Claude Code skill for this repo, or reworks one that is here. Use when Louis asks for a skill, when a procedure keeps being explained again in threads, or when a skill under .claude/skills is added, renamed, split or rewritten. Holds the research first, whether the job is a skill at all, the name and the description, the body's shape, how it is wired in, and how it is tried before it is shown.
---

# Write a skill

A skill is a procedure Claude loads for one job. Only its description is in view all the time, and its body loads
when the job comes up. Five stops come first.

1. **A hard stop is never in a skill.** The body loads on Claude's judgement, so a rule that must hold on every
   turn, such as "never push without Louis's word", goes in `src/docs/CLAUDE.md` (`.claude/README.md`).
2. **Research first** (Louis, 2026-11-13: "do research first"). Read Anthropic's skill guidance and the repo's
   own skills before a line is written, and say what each part rests on. Nothing about how skills work is said
   from memory.
3. **Look for one that is already there.** A job that an existing skill nearly covers changes that skill. Two
   skills that both fit one job make Claude guess.
4. **Show it with the work.** The whole file, its sources, and what it was tried on. A skill is never final: one
   that fell short is changed to fit, in the same work or a docs commit beside it.
5. **Never "not tried".** A new or changed skill is run on its test jobs in a fresh session before it merges
   (Louis's pick, 2026-11-21). A thread can't start that session itself, so it asks for one.

## Is it a skill?

Where a piece of guidance goes decides when Claude sees it. Pick by the question it answers.

| It answers | It goes in |
|---|---|
| What must hold on every turn | `src/docs/CLAUDE.md` |
| What must be refused, whatever Claude reads | A permission rule or a hook in `.claude/settings.json`, on Louis's word |
| How one kind of file is written | Its rules file in `.claude/rules/`, loaded by `paths` |
| How to do one job, in order | **A skill** |
| How a tool or a project is used, for a person too | A guide in `src/docs/guides/`, which the skill points at |
| Why a design is the way it is | An ADR, only on Louis's yes |

A one-off answer is none of these. A skill earns its place when the same procedure has been needed more than
once, or when getting it wrong costs a lot.

## The steps

1. **Research.** Read these, and note what you take from each.
   - Anthropic's *Skill authoring best practices*:
     `https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices`.
   - Claude Code's *Skills* page, for the header's fields and how skills load:
     `https://code.claude.com/docs/en/skills`.
   - Two or three skills in `.claude/skills/`, for the shape this repo uses.
   - For a job with its own craft (writing, design, research), the sources of that craft, as `write-the-copy`
     cites GOV.UK and NN/g and `write-the-docs` cites Diátaxis and Google. A skill's rules come from somewhere a
     reader can check.
2. **Write its three test jobs first**, in `tests.md` beside the skill, as `ship-it` has. Each is an ask in
   Louis's own words with the setup it needs, what must happen, and what must not. Anthropic's guide asks for
   them before the skill's text, so the text is written to pass them. A skill that is changed gets a job for
   what the change is for.
3. **Name it** as a verb and what it acts on, lowercase with hyphens, as the others are: `fix-a-bug`,
   `draw-a-diagram`. At most 64 characters, never `claude` or `anthropic` in it, and never a vague word such as
   `helper` or `tools`. The folder and the `name` are the same (`SkillFilesTests`).
4. **Write the description.** It is all Claude sees when it decides whether to load the skill, so it says what
   the skill does and when to use it, with the words a person would use for that job. Write it in the third
   person, as Anthropic's guide asks (Louis's pick, 2026-11-18): what it does ("Draws, changes or fixes a picture
   in the docs"), then "Use when…", then "Holds…". Keep the use case first, since the listing cuts a long
   description, and stay under 1,024 characters. No colon followed by a space, which breaks the YAML header.
5. **Write the body** in this order (the shape every skill here has):
   - One or two lines on what the job is, then **the stops first**, numbered, at most seven. When a long session
     is compacted, Claude Code puts back only the first 5,000 tokens of each skill it used, newest first, and
     25,000 in all, so an older one can be dropped whole. What must never be missed is at the top.
   - The **steps**, numbered, one action each, in the order they are done. A job with a subject outside the repo
     (a tool, a platform, a law, a market, a craft) has a step that says what to read on the web first, and where
     (Louis, 2026-11-21: "it is important that all these skills do research on the internet first on the subject
     where needed").
   - The **detail** after the steps, under headings that say what each part is for: a table to look things up,
     the rules of the craft with their sources, an example.
   - **Checks**, then **Handing it over**: what is shown to Louis, and where the work goes next.
   - **`## An example`**: one worked case of the job, from real work in this repo, so the style and the level of
     detail are shown, not only described.
   - **`## References`**, last: the ADRs, guides and outside sources its rules rest on, linked, so a reader can
     check where a rule came from. Louis, 2026-11-18: "a skill should always include references and an example".
     `SkillFilesTests` holds both headings.
6. **Wire it in.**
   - A row in the *Skills* table of `src/docs/CLAUDE.md`, as `` `/name` ``, under its group, and a row in
     `.claude/README.md`'s table. `SkillFilesTests` holds that `CLAUDE.md` names exactly the skills there are.
   - Every file of the skill in the solution's `.claude\skills` folder, as the others are
     (`SolutionLayoutTests`).
   - A rules file or a guide that should send Claude to it gets one line with the link.
7. **Try it.** Give each job in `tests.md` its own fresh session, which knows nothing of this one and is given
   only the job's setup and its words: a loaded skill stays loaded, so loading is judged only there. Watch two
   things: does the skill load from its description alone, and does the work follow its steps? Each miss goes
   back into the file, then try again, and what happened goes under *Tries* in `tests.md`. In Rider that is a
   new session or a fresh subagent. A cloud thread asks for a fresh thread, and passes on what it found. Where
   the session has Anthropic's `skill-creator`, use it beside this skill: it runs the jobs as evals and tunes
   the description, and this skill keeps our rules.
8. **Run the tests** of what it touched:
   `dotnet test src/tests/engine/LouisAgent.Core.Tests --filter "FullyQualifiedName~Docs|FullyQualifiedName~SolutionLayout"`.

## How the body is written

- **Only what Claude doesn't already know.** Every paragraph costs room in the context each time the skill loads.
  Cut what any good engineer would do anyway, and keep what is true only here: our commands, our paths, our
  tests, Louis's rules.
- **Louis's own words, with their date**, for a rule that came from him, so a later reader knows it is his and
  not a guess: "Louis, 2026-11-17: …".
- **Exact where a step is fragile, free where it takes judgement.** A command that must run one way is written
  out in full, in a code span. A step that needs judgement gets the rule and its reason, not a script.
- **One word for one thing** across the whole file. A step is not also a task and a stage.
- **Plain words, in short sentences**, as every doc here is written (`.claude/rules/docs.md`). A table where the
  reader scans, paragraphs where it explains.
- **Detail one link away, never two.** A long how-to stays in its guide, and the skill names the guide and the
  part to read. Claude may read only the start of a file it is sent to from another link.
- **At most 200 lines** (`ClaudeMdSizeTests`). A skill that grows past that splits by job, or moves its how-to
  into a guide.
- **Nothing that dates**, such as "until the new menu ships". What is true today goes in, and the plan holds the
  rest.
- **No hard stop and no secret.** A stop that must always hold is in `CLAUDE.md`. A key, a password or a private
  address is never in any file here.

## An example

Anthropic's guide says examples show the style and the level of detail more clearly than a description of them
does. So here is a small skill in this repo's shape, written for a real job. It is an example only, not a skill
here. Its commands are the ones in [Write and run tests](../../../src/docs/guides/write-tests.md).

````markdown
---
name: regenerate-golden-files
description: Regenerates the golden files that pin what the model reads or what a component draws, and reviews
  their diff. Use when a prompt, a tool's text or a component's markup changed on purpose and a snapshot test
  fails. Holds the commands per test project and what to read in the diff.
---
# Regenerate the golden files

A golden file pins what the model reads, or what a component draws. A change made on purpose rewrites it, and its
diff is the review of that change.

1. **Never regenerate to make a test pass you don't understand.** Read why it failed first.
2. **Never leave `LOUIS_UPDATE_GOLDEN` set.** Every later run would rewrite the files instead of checking them.

## Steps

1. Run the failing test project once with the variable set, as
   `LOUIS_UPDATE_GOLDEN=1 dotnet test src/tests/web/LouisAgent.Web.Tests`.
2. Read `git diff` on the golden files. Every changed line should come from your change.
3. Run the same tests again without the variable. They pass.
4. Show the diff with the step, and commit the golden files with it.

## An example

A prompt's wording changed, and `ModelRequestSnapshotTests` failed on the new line. The diff showed only that
line, so the golden file was committed with the step.

## References

- Write and run tests, *Regenerate a golden file*
````

What makes it good, by Anthropic's guide:

- **The description says what and when**, in the third person, with the words a person uses for the job. A bad
  one is "Helps with tests". It doesn't say which tests, or when to load it.
- **The stops come first**, two of them, each with its reason.
- **The steps are short and exact.** A command is written out in full, because it must run one way.
- **Only what Claude doesn't know, and short.** It holds our variable, our paths and the trap of leaving the
  variable set. Anthropic asks for under 500 lines, and ours are at most 200 (`ClaudeMdSizeTests`).

## The header's fields

Claude Code reads more fields than `name` and `description`. Use one only when the job needs it.

| Field | Use it when |
|---|---|
| `paths` | The skill is wanted only once a matching file is open. It stays out of the list of skills until then, so never use it for a job that starts before its file exists, as a picture's does |
| `disable-model-invocation: true` | Only a person should start it, with `/name`, never Claude on its own |
| `argument-hint` | It takes what it works on after the command, as `[pull request number]` |

## Checks before it is shown

- The description, read alone, says what it does and when. Would Claude pick it for the jobs it was tried on,
  and not for a nearby job another skill owns?
- The stops are at the top, and none of them is a hard stop that belongs in `CLAUDE.md`.
- Every command in it was run once, and every path, test and `file:line` it names, its example's too, was opened
  that day. One that moved is corrected, never copied from the old text.
- Every rule names where it comes from: Louis's words, an ADR, a test, or a source on the web.
- It has `## An example` from real work, and `## References` with every source linked.
- It has its three jobs in `tests.md`, and each was run in a fresh session, with what happened written down.
- At most 200 lines, and the Docs tests pass.

## Handing it over

Show Louis the whole file, the research it rests on with links, and the jobs it was tried on with what happened.
A choice the research doesn't settle, such as which of two skills a job belongs to, goes to him through
`/put-a-finding`. When the job turns out not to be a new skill, because it is a hard stop or another skill covers
it, hand that over the same way, with the draft text for where it does go. The technical writer builds skill files
(ADR 0145), and reports each change under *What I found lacking*; it is committed through `/ship-it`.

## References

- Anthropic, [Skill authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices):
  the description, concise bodies, the examples pattern, the 500-line limit
- Claude Code, [Skills](https://code.claude.com/docs/en/skills): the header's fields and how a skill loads
- Anthropic, [Equipping agents for the real world with Agent Skills](https://www.anthropic.com/engineering/equipping-agents-for-the-real-world-with-agent-skills):
  progressive disclosure
- [The docs rules](../../rules/docs.md), how every text here is written
