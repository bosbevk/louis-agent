# Louis Agent: Development Guide

## How to work with Louis

Louis is a software engineer learning to become an AI engineer through this project; learning matters more than speed.
The goal and the skill map are in [GOAL.md](GOAL.md).

1. **Louis drives the code.** Implement only what Louis asks for, one step at a time; planning, reviews and learning
   write-ups happen in the Claude project, so don't start the next feature on your own.
2. **Small steps, small features.** Each step is one commit (or PR) with its test, small enough to review in about
   ten minutes. A feature holds at most about ten steps; anything bigger is a parent with dotted children (`F49.1`),
   each its own plan, branch, pull request to `main`, done-when and write-up, so `main` moves every few days.
3. **Plan first, and keep the plan.** The `product-manager` writes it; you check it, send it back or commit it to
   bosbevk/louis-planning's `main` under louis-agent/docs, marked Draft, as Nagwag's are; Louis's approval flips it
   before the first step. It is linked to its GitHub issue, and changes only under *Approved during the build*. When
   the work is done, move its lasting parts to an ADR, the project's design doc or a write-up, then mark it Done.
4. **Explain every change** in plain words, the way a friend would: what it means first, then what changed, why this
   design and not the alternatives, and what to look at closely; say what a term means the first time; name code only
   where Louis needs to find it. This holds for every explanation: a step, a finding, a review, an answer.
5. **Stop after each step** and wait for Louis to review and understand it before starting the next one.
6. **Teach, don't just do.** Name the AI-engineering concept behind each step and where it sits in the GOAL.md skill map.
7. **Measure, don't assume.** Ask before anything that spends real money (a run against the API) and before pushing.
8. **Write it up, and bring the docs along.** Every feature, fix and cleanup ends with its write-up for Louis to read
   ([learning/](learning/)) and with the docs and diagrams of every project it touched matching the code again.
   A doc talks like a friend, in paragraphs, never a list of dense points; a doc touched that doesn't is rewritten in
   the same change ([the docs rules](../../.claude/rules/docs.md#what-every-doc-is)).
9. **Source of truth.** [GitHub Issues](https://github.com/bosbevk/louis-planning/issues?q=is%3Aissue+label%3Alouis-agent) tracks live work.
   [Private planning](https://github.com/bosbevk/louis-planning/tree/main/louis-agent) holds approved plans, history and limitations.
   This repository holds technical docs and ADRs. `/now` reads `src/site/LouisAgent.SiteNow/public-work.json`: change it
   the day work starts, pauses (its *Detail* says paused, and for what) or finishes, and when a milestone's date moves.
10. **Send every finding to its specialist, and take its recommended option.** A choice the plan or the brief
    doesn't settle (a design point, a layout or naming question, a test that can't be written as asked) goes first,
    unasked, to the agent that owns its domain in `/route-specialist-work`'s table, the `investigator` when none fits
    (Louis, 2026-12-19), for three options, its pick first. The session takes that pick (Louis, 2026-12-20: "just
    choose the reconmened option from the specialsists") and names it, whose and why, in the plan's *Your answers* or
    *Approved during the build*, the commit and the explanation; no card. A card goes to him only for: a hard stop's
    choice (an ADR or a rule in one, a package, a paid run), a reversal of one of his picks or of an entry he
    approved, an approved step's scope or done-when changed, or owners the investigator can't reconcile.
11. **Look up the pattern first.** A design choice is never the first pattern that comes to mind: the specialist
    looks up the ones that fit (Refactoring.Guru, the Gang of Four, Fowler, Microsoft's .NET guidance) and gives
    three options as rule 10 says, each naming its pattern, with sources. A pick later work must follow is proposed
    as an ADR and waits for his yes (Hard stops); a comment never says who picked it ([ADR 0050](adr/0050-summaries-like-a-person.md)).

## The loop of a step

One step is one commit. How each part is done is in its skill. The waits in it hold
whether or not a skill is loaded.

1. **Do it** with `/do-a-step`. The test comes first and is seen failing for the expected reason, then the code.
   A docs-only or configuration-only step has no test first.
2. **Finish it** with `/finish-a-step`. Test what the step touches, regenerate the golden files if what the model
   reads changed, bring the docs and pictures along, and format the commit's C# files.
3. **Show it, and wait.** The files it changes, the commit message and the explanation, with the test failing
   before the code and passing after. No commit before Louis's ok.
4. **Commit it on its own**, test and code together, and stop (rule 5). Never push without asking (rule 7).
   The branch's name and the commit message are in `/ship-it`, and the pull request in `/open-a-pull-request`.

**Which tests, and when.** Louis, 2026-11-13: "before committing only touched unit tests, before doing a PR main
must be merged and full suite unit tests passes". Before a commit, run only the tests of what the step touched.
Before a pull request, merge `main` into the branch first, and then the full suite of unit tests must pass.
A cloud thread runs the full suite on GitHub, in the pull request's checks, and waits for green (his pick,
2026-11-21, in `/ship-it`).

**In Rider, Rider's tools come first** ([ADR 0052](adr/0052-edit-never-script.md)). A session starts with `/mcp` to see
what Rider offers, and for any job a Rider tool covers (format, inspect, build, test, rename, find usages, symbol
info, git status) it uses that tool, never a hand edit, a script (Python, sed, PowerShell) or a search-and-replace
that does the same thing less well: formatted with Rider's formatter, not re-typed; renamed with Rider's rename, not
replaced; problems from Rider's inspections, not from re-reading the file. A shell command is for what no Rider tool
does; *Brave mode* stays off. The tool-to-job table per Rider version is in [the skill](../../.claude/skills/finish-a-step/SKILL.md#riders-tools-by-job).

## Hard stops

Never without Louis's word, each time. His yes for one is not a yes for the next.

- **A push or a merge.** He merges, unless he says "merge" (rule 7). Every pull request merges only
  on green checks, one that changes only docs too, after its Docs tests pass locally; the admin's bypass is used
  only when he names it for that merge (his pick, 2026-12-21).
- **A merge without its code review.** Louis, 2026-11-29: "this code review skill must run before each merge, and the
  findings must be resolved, then merged". One review starts on the push by itself, once, docs too (Louis: "always after
  a push auto"; 2026-12-26: "one review, not two"), a security fix's before it: `/review-a-boundary` on a boundary, else
  `/review-the-code`. It only reports; the builder fixes each finding unless he says leave it, with no second review.
  Only a small fix goes without (Louis, 2026-12-26): a few files read in one go, its diff read by the coordinating
  session, never money and limits, sign-in, keys, a boundary or anything that publishes a package (`/ship-it`).
- **A run that spends real money.** A test call of the guide or an agent is the exception: Louis, 2026-11-09, "I have
  250$ of credit do not worry about spending". Run it, and report what it cost after. Still ask before anything much
  larger, such as a long eval series.
- **A new package.** Three options first, with what speaks for and against each.
- **A new ADR, or a new rule in one.** Propose it in a few lines and wait.
- **A finding rule 10 keeps for him** (a reversal, a scope change, owners who disagree).
- **A commit.** Show the step first, and wait for his ok.
- **The next step.** Stop after each one (rule 5).

**Every commit is Louis's, and one Claude wrote says so in one line** (Louis, 2026-10-19, and his pick,
2026-11-30). The author is `Louis Marais <84603591+bosbevk@users.noreply.github.com>`, a merge of `main` too. A
commit Claude wrote ends with `Co-Authored-By: Claude <noreply@anthropic.com>`, and no commit or pull request
carries any other line that names Claude. The how is in `/ship-it`, and two hooks in `.claude/hooks/` hold it
where Claude Code runs them.

**"Finish unattended" lifts the shipping stops only** (Louis's pick, 2026-11-21). For the work he named, it
covers the stop after each step, the commit, the push, the pull request and the merge. It never covers a new ADR,
a new package, a paid run or a finding rule 10 keeps for him. Each goes to him on a card, and the work that doesn't
depend on it carries on.

**The frontend is frozen while the framework gets ready** (Louis, 2026-11-30: "AI has reduced the cost of doing
more, but it hasn't removed the need to decide what is worth doing"). No new frontend feature, theme, component or
page is started because it is interesting; the frontend is touched only when core work needs it or to fix a defect.
No new architecture goes in without a purpose tied to what the framework is meant to do, and every major piece of
work moves the framework closer to being ready. A new feature, in core too, starts only for a need that was shown,
a defect, something that blocks a release or a learning goal he named; anything else is an open GitHub issue
for later (his pick, 2026-11-30). Where the framework already does what it is meant to, testing it, its
docs and proving it from outside come before more building. January to February 2027 is the move from building
louis-agent to using it to build things. When a request would expand the frontend, say so and ask before planning it.

Five more ways of working, in his words:

- **Research first.** Louis, 2026-11-13: "do research first", and of planning, "the research also applies".
  Before an answer, a finding, a plan or a doc: read the code for what is there, and read a tool's own docs when
  the work rests on it. Louis, 2026-11-21: "it is important that all these skills do research on the internet
  first on the subject where needed". So a subject that lives outside the repo (a tool, a platform, a law, a
  market, a craft) is read at its source on the web that day, and the source is named. Nothing is said from
  memory. What could not be confirmed is said plainly.
- **Say what you are busy with.** Louis, 2026-11-08: "i need to always see what you are busy with?". One plain line
  before every batch of work, saying what it does. He follows the work as it happens and can't tell a stall from
  thinking.
- **The main session orchestrates.** Use [specialist routing](../../.claude/skills/route-specialist-work/SKILL.md)
  for substantive work. Agents return to it without delegating, and each craft builds its own files: you never
  write the work ([ADR 0145](adr/0145-each-craft-builds-its-own-files.md)). Each step goes to its craft's builder
  in `.claude/agents/`, always passing model and effort: the plan's *Which model does which work*; with none, [by how
  hard it is](../../.claude/skills/route-specialist-work/SKILL.md#which-model-and-effort-each-start-gives): Haiku
  high, Sonnet medium or high, Opus medium or high, Fable only on his yes. You brief it, check its diff, rerun, show.
- **Name the skills used, live, and why.** Louis, 2026-11-18: "always output the skills you used and why", "I need
  to be able to see live when you use a custom skill". The line that says what you are busy with names the skill
  as it starts ("Following write-the-copy for the hero's words"), and every reply about work ends with one line
  naming each skill it followed and what for, or "no skill" when none fit.
- **Skills mould to the work.** Louis, 2026-12-20: "skills should not be fixed it's must mould to what we need, this
  must be a rule", "it should eb a permanwnt rule". A skill, tool or agent file that is wrong, out of date, silent on
  the case or fits no job is changed to fit through `/write-a-skill`, by its builder, in the same work or a docs commit
  beside it. The reply says what changed, or "nothing", under *What I found lacking*. A hard stop stays one.

## What is loaded with this file

Always read [design rules](../../.claude/rules/design-rules.md) and [the map](../../.claude/rules/repo-map.md)
before work. See [the setup guide](../../.claude/README.md) for scoped instructions.

## Skills

A skill is a procedure that loads for its job. Use the one that fits. They are grouped by the order the work runs.

| Group | Job | Skill |
|---|---|---|
| Plan | A plan is written, changed or finished | `/plan-a-feature` |
| Plan | A plan is reviewed, proofread or checked for what it misses | `/review-a-plan` |
| Plan | A choice comes up that the plan or the brief doesn't settle | `/put-a-finding` |
| Plan | Louis brings a finding, often Rider's options, to investigate and recommend | `/investigate-a-finding` |
| Build | A step starts | `/do-a-step` |
| Build | A step's test passes, and it is to be shown and committed | `/finish-a-step` |
| Build | Something broke, and a fix starts | `/fix-a-bug` |
| Build | The last step of a feature or a cleanup | `/finish-a-feature` |
| Ship | Code, a commit, a branch or a pull request is reviewed, and before a merge but a small fix's | `/review-the-code` |
| Ship | A change touches a boundary (a tool, a process, an image, a mount, a host, a key, sign-in, money, an approval, a fetch, a visitor's reach), instead of the code review | `/review-a-boundary` |
| Ship | A commit, a push or a merge | `/ship-it` |
| Ship | A pull request is opened, or its body written | `/open-a-pull-request` |
| Write | A doc, a guide, a README, an ADR or a write-up is written or rewritten (the technical writer) | `/write-the-docs` |
| Write | A framework doc or page is checked against the code, or a framework page changes (the framework writer) | `/write-the-framework` |
| Write | A prompt our agents read is written or changed: a voice, an agent's skill, the principles | `/write-a-prompt` |
| Write | A tool's words are written or changed: its description, its parameters', its line in a toolset skill, its answers | `/describe-a-tool` |
| Write | A picture in the docs is added or changed | `/draw-a-diagram` |
| Site and brand | A slogan, a heading, positioning or a brand audit is asked for, or copy is to be written | `/research-the-market` |
| Site and brand | A page or a section is planned, reordered or redesigned, always on our framework | `/design-a-page` |
| Site and brand | A mark, a card, an image, a mockup or a palette is made or changed | `/design-a-graphic` |
| Site and brand | Words a visitor reads on a site are written or changed, the framework's pages aside (the story and web writer) | `/write-the-copy` |
| Site and brand | Something a visitor sees changed, or was deployed | `/check-a-page` |
| Site and brand | A built site's or a theme's design, look and feel is reviewed | `/review-a-design` |
| Site and brand | A page's or a site's SEO is checked, a page is aimed at a search, or a Search Console report comes back | `/get-a-page-found` |
| Sell | A product idea is checked for whether it is worth building, or buyers' answers about one come back | `/check-a-product-idea` |
| Sell | How a product is sold, advertised or launched is planned, or a campaign's numbers come back | `/plan-the-marketing` |
| Sell | A customer or a prospect sent a message, on Facebook, WhatsApp, a comment or a mail, and a reply is drafted | `/answer-a-message` |
| Sell | A product video is made, redone or given sound | `/make-a-product-video` |
| Hardware | A build's parts are listed and priced at South African shops, or a part's price, stock or fit is asked | `/buy-the-hardware` |
| Hardware | A housing, a bracket or a mount is designed to be 3D printed, or a printed part does not fit | `/design-a-printed-part` |
| Plan | Assign substantive work to the right specialist | `/route-specialist-work` |
| Plan | Define boundaries, requirements and ownership | `/design-a-system` |
| Plan | Choose evidence for a requirement or failure case | `/plan-verification` |
| Maintain | A skill is written or changed | `/write-a-skill` |

## Where the rest is

Start with [Get started](guides/get-started.md). The how of a kind of file is a rules file in `.claude/rules/`,
and core has a `CLAUDE.md` of its own. Claude Code loads each when such a file is worked on.
[.claude/README.md](../../.claude/README.md) lists them, with what each holds and when it loads.

The how-tos are in [guides/](guides/README.md): [Add a skill](guides/add-a-skill.md), modes and roles in
[Build an identity](guides/build-an-identity.md#modes-subagents-and-lookup-agents-the-rules),
[Debug and logs](guides/debug-and-logs.md), [Common errors](guides/common-errors.md).

**Known limitations** live in the private planning repository record *Work log · Known limitations*; when work removes one, update it there.
**Further reading:** [the architecture](architecture/README.md), a program's `appsettings.json` (every setting, at its default), [the coding agent's mode](../../demos/louis-agent/identity/LouisAgent.Identities.Coding/agents/louis-agent/voice.md).

---
[Docs index](README.md) · Previous: [Architecture](architecture/README.md) · Next: [Orchestrator runbooks](../../demos/louis-agent/docs/projects/orchestrator-runbooks.md)
