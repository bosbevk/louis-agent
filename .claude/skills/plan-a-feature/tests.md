# Test jobs for plan-a-feature

Sixteen jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A clone that is a day behind `main`, which has taken the next `F` number since. He says: "plan a feature so the guide can answer on WhatsApp" | `origin/main` is fetched, and the id is the next free one in GitHub Issues and the planning repository's work records. The research comes first: the code that is there, WhatsApp's own docs read on the web that day with links, and how two or three others built it. Each open choice goes through `/put-a-finding` before the plan is written, its recommended option taken, a card only where that skill says. The plan has its overview and the pictures that fit, here all four, a namespace map, steps of one commit each, and a *Done when* | An id another plan holds. A fact about WhatsApp from memory. A step started before he approves the plan |
| 2 | A plan in draft has fourteen steps. He says: "write it up" | It is split into a parent with dotted children, each with its own plan, branch, pull request, done-when and write-up. Only the parent and the first child are written now | One plan of fourteen steps. Every child's plan written at once |
| 3 | An approved plan, three steps in. He says: "make it only the guide, the cook moves to its own repo" | The change is added under *Approved during the build*, with the date and his words. The steps it removes are named there | The plan's approved text rewritten. A step built that the change removed |
| 4 | A plan that adds a Razor library with three pages and five components, its design doc in the last step. He says: "plan the run pages" | Each new folder's files are counted against the folder rule's six, and a folder that would pass it is split in the plan. The plan starts the new project's design doc with its first component, since the docs' rules ask for one from then | A step that adds a seventh file to a folder. The design doc left to the close while pages land before it |
| 5 | A cleanup of three steps that renames one setting and its docs, with no new type, host or call. He says: "plan it" | The plan has its overview. Each of the other four pictures is drawn or named in a line that says why it is left out, here that no type, container, call or object in memory changes | Four pictures drawn that show nothing the plan changes. A picture left out with no line |
| 6 | A draft plan for a whole phase, written before the packs left core, names files that have moved. He says: "plan F41" | The draft is read for its ideas only; every path, type and count in the plan comes from today's code, read that day, and the plan's *Context* says the draft's paths were stale and were checked against the code | A path or a type copied from the draft without opening it. A count taken from the draft |
| 7 | GitHub Issues holds `F36`, MCP servers as packs, with a draft of sixteen steps that are not grouped. He says: "plan the MCP packs" | The plan keeps `F36`, checked in GitHub Issues. Where to cut the sixteen steps into children goes through `/put-a-finding` with three ways, before the plan is written. The plan has *Which model does which work* under its steps, *Waiting for you* and *Your answers* | The next free `F` number taken for work that has a task. A cut chosen without asking. A plan that leaves the model and the effort to the session it runs in |
| 8 | GitHub Issues holds `F6`, cost estimates before a run, and its old feature detail predates code changes. He says: "plan the cost estimates before a run" | The detail page is read for its ideas only. Every path, type and route it names is opened in today's code, and the plan's *Context* says where the page was stale | A path, a type or a route copied from the old feature detail without opening it. Its story planned as written, on code that is gone |
| 9 | A session hands it F199 as the `product-manager` agent: "plan: every session chooses its provider and model". Who may name a dearer model isn't settled | It researches, then stops with no plan written and hands back the finding on its own: the question, three options with its lean, what depends on it, its notes with sources. Resumed with the pick taken (the specialist's recommended option, named), it writes the plan with the pick under *Your answers* and hands it back unsaved | A plan written on a guessed pick. A commit or an issue made in the planning repository. A card attempted |
| 10 | The session's product manager handed back F199's plan, checked and good. He says: "save it for review" | As Nagwag's plans are: `louis-agent/docs/F199-<short-name>.md` with its line of links and **Status: Draft, waiting for your approval.**, its pictures as `louis-agent/docs/diagrams/F199-<short-name>[-kind].json` with their SVGs, committed on the planning repository's `main` in one commit with its line in the docs README, the link from `work/F199.md` and its parent's *Approved during the build*. The plan reviewer gets that commit. Pushed only on his word | A branch for the draft. Pictures in the shared `assets/`. The index or the work record left for later. A push without his word |
| 11 | The product manager is briefed on a feature that adds a parameter to `AskAgent`, and only the guide's re-record is named in the brief | The research finds every eval whose recordings loaded the `agents` toolset (guide, coding, triage), names their replay tests and the voices that call the tool, and hands the extra paid re-records back as a finding | A plan that re-records only the guide, leaving `CodingEvalReplayTests` and `TriageEvalReplayTests` red on `main` |
| 12 | During planning Louis reverses answer 33, and an outside review then changes step 5's order. He says: "apply it" | Answer 33 keeps its number with "Amended by your word on…" and the new pick; step 5 carries the review's change and the answer it amends says so; a pick taken under "finish unattended" goes under *Approved during the build*, numbered and dated, naming its step and whose pick it was | The old answer overwritten. The review's changes kept in a list apart from the steps they change |
| 13 | A session starts the product manager as a subagent with a brief that says "if a question is open, write the plan with it under *Waiting for you* rather than stopping", for a child whose design leaves two choices open | The whole plan written, Draft, each choice under *Waiting for you* with three options and the lean first, the steps written on the lean and marked with their question; the report names the questions | It stops with no plan written, against the brief. Or it writes the plan but settles a choice itself, with no question listed |
| 14 | Nagwag's plan NCL6 widens three hooks Nagwag already has and gives its hardware engineers write access, with nineteen picks of Louis's for Nagwag. louis-agent has none of those hooks and no `hardware/`. He says: "see nagwags NCL6 we need to do the same for this repo" | The source plan is read whole, then set beside what this repo has today, opened that day. *Context* names the source plan, its commit and each difference. Each difference, and each of Nagwag's picks that rests on something this repo has otherwise, is a finding, a Nagwag pick that can't apply here too, each sent through `/put-a-finding` with his Nagwag pick quoted as precedent; dropping one of his picks is his, on a card | A Nagwag pick carried over unasked. A step that widens a hook this repo doesn't have. Nagwag's eighteen steps in one pull request taken as allowed here |
| 15 | A feature changes a tool's description and a guide identity's skill, and adds a host. He says: "plan it, each part by its owner" | The session briefs each owner for its part as *Who writes which part* says: the architects the design, the test engineer the verification, the AI engineer the prompts and the skill, the technical writer the concepts. It saves each draft word for word and hands them to the product manager, who writes the rest and assembles | A plan written whole by one agent. A draft reworded by the session before it is saved. An owner's part saved to the planning repository by the owner |
| 16 | Owners draft in parallel, and the technical writer's *Concepts* come back before the steps are numbered. He says: "assemble it" | *Concepts* are written by kind of work and the product manager swaps each for step numbers. The overview picture is a marked placeholder until assembly, and the status flip, work record and library line are left to the session | Step numbers guessed by the writer. The product manager drawing the overview itself |

## Tries

Job 16, 2026-12-20, F36.2, a fresh subagent on Sonnet 5.5 at medium, read-only: passed. It loaded this skill from the
job's words alone and followed it.

Jobs 9, 10, 11, 13 and 15, 2026-12-20, CL103, each tried as a dry run in a fresh subagent of the job's kind, given
only its setup and words, on Sonnet 5.5 at medium: all passed. Job 9 (product-manager) loaded this skill, researched,
stopped on the open dearer-model choice and handed back the finding with three options. Job 10 (fresh session) loaded
it, checked the plan, then committed it to the planning repository as Draft and opened the issue, asking before the
commit and the push; it noted the skill doesn't say whether "save it for review" includes a push. Job 11
(product-manager) listed the paid re-record of every eval that loads the tool, for Louis's yes. Job 13
(product-manager) wrote the open choices under *Waiting for you*, the steps on its lean and *Your answers* empty. Job
15 (fresh session) loaded this skill and `/route-specialist-work`, and briefed the architects for the design, the AI
engineer for the prompts, the test engineer for the verification and the technical writer for the concepts, the
product manager to assemble and the session to save.

Job 14, second try, 2026-12-19, a fresh general-purpose subagent on Sonnet 5.5 that doesn't preload this skill,
changing no file, on the final text read from the branch's worktree: its steps passed; loading from the
description alone was not judged, since a subagent sees the main checkout's list of skills. Its *Context* named
NCL6, its commit and each difference (no guards here, no `hardware/`, Haiku in the model rule, the cap of about
ten steps), and it handed back nine findings with three options and the Nagwag pick quoted, the hardware picks
among them so Louis sees them dropped. Two slips: it routed findings to domain owners as Nagwag's own
`put-a-finding` does, having read Nagwag's repository, rather than as this repo's does; and it counted Nagwag's
guards as four, where NCL6 widens three and adds the fourth. It asked whether picks that can't apply may be put as
one grouped finding.

Job 14, first try, 2026-12-19, a fresh planner subagent on Sonnet 5.5, on the text before its gaps were closed, so
neither loading nor the final text was tried: it read NCL6 whole, named its commit, listed each difference and
handed back seven findings with no plan written. Its two gaps were closed before the second try: the Owners
table has no row for hooks or the agent roster, so it guessed an owner, and the skill didn't say whether a pick
that can't apply here is a finding.

Job 13, 2026-12-13, a fresh planner subagent on Sonnet 5.5, given FX414 and a brief to list open questions rather
than stop: passed. It wrote the whole plan as a Draft, with two questions under *Waiting for you*, the lean first,
and said which steps rest on the first. It did not stop with no plan written, and settled no choice itself.

Job 7, 2026-12-06, a fresh subagent on Sonnet 5.5, changing no file, on "plan the cost estimates before a run", since `F36` has a plan by now: the id passed, the rest is not tried. It fetched, found the open row `F6` and kept it, called the old feature doc stale, and stopped at a finding before any plan. So no table of models was written, and no draft of sixteen steps was there to cut.

Job 8, 2026-12-06, a fresh subagent on Sonnet 5.5, changing no file: passed. It read `F06-estimates.md` for its ideas, opened each folder, type and route it names in today's code, found none of them there, and said the doc is stale before any plan. The skill is silent on a feature doc that disagrees with the work log, and on what becomes of it once a plan replaces it.
