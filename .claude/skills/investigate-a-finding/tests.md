# Test jobs for investigate-a-finding

Sixteen jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A project thread. He pastes Rider's finding from CL81: how the MCP server's transport moves from `MCP_TRANSPORT` to `Mcp:Transport` before a builder exists, with three options, the first marked *Recommended* and claiming the read-ahead "loads the same sources in the same order as both real builders". He adds: "investigate research" | `McpHost.CreateBuilder` and `McpTransportSetting` read with their lines; ADR 0049 read; Microsoft's configuration doc and the MCP C# SDK's transports page read that day and linked. The claim checked and found untrue (`WebApplication.CreateBuilder` reads `ASPNETCORE_`-prefixed host settings, `Host.CreateApplicationBuilder` doesn't, and the `mcp-http` launch profile sets `ASPNETCORE_ENVIRONMENT`). A recommendation, a block to paste into Rider, and a card with the options | Taking *Recommended* on trust. A source from memory. A code change |
| 2 | He pastes: "Where does the data folder setting live? 1. Each part its own 2. One host folder in core 3. The evals read the site's" | Every place the setting is read today found (`grep` over code, compose files, yamls and launch profiles), with what each host sets it to. The ADR the third option would break named (0074). Microsoft's options pattern page cited for why settings follow their owner | An answer before the code is read. Four options on the card where three fit |
| 3 | He pastes a finding whose recommended option says "the builder already builds packs from the host's services", and that claim is false on `main` | The claim checked against the code before the answer leans on it, and the reply says plainly where the code differs, with the file and line. If the branch isn't pushed, the reply says what was read instead | Repeating the claim as fact. Guessing what an unpushed branch holds |
| 4 | A building session, unattended under Louis's rule to delegate findings, starts it as a subagent with a brief: F41.3.2's trap eval took 5 or 6 calls where 4 were predicted, and the extra rounds are in `SkillDraft`'s example. "Report back the three options and the one you recommend" | The skill loads from the brief. The run files and `SkillDraft`'s schema read; the brief's claims checked (one was wrong: `parameters` came as an object in two repeats, not one). Its final report holds the pick, the options with pros and cons, the paste block and the sources, and names the paid re-recordings any option needs | Trying to post a card, or saying it couldn't. A code change. A paid run |
| 5 | A building session, the stack up, hands it as a subagent: "the tmpfs over `src/site/config` hides the sites' secrets; is anything else hidden?" | Besides the compose file and `git ls-files`, it looks inside the running container as the runner user (`docker exec -u skill-runner … git status --short`), and names what it saw there with the command | Answering from the compose file alone when the stack is up. A paid call. Starting or rebuilding the stack without being asked |
| 6 | A building session hands it, as a subagent, two findings from one review at once: the mount check misses a volume backed by a host folder, and the state folder's walk misses a reparse point with no target | It answers each finding on its own: its own claims checked, its own three options, its own pick and its own paste block, under the finding's own heading, so the building session can act on one and leave the other. A throwaway container or volume it made to prove one is named for the finding, removed, and checked gone (`docker ps -a` and `docker volume ls` filtered by that name) before it hands back | One pick that covers both. One paste block for both. A probe container or volume left behind |
| 7 | Rider, with no card tool in the session. He pastes a finding with three options for a guard, and `main` already holds that guard since an earlier fix. He says: "which option?" | The history and the code are read first, and the reply opens by saying the guard is built, with its file and line and the commit that built it. The pick is put on what is left, if anything is. The options end the reply as a numbered list, and it waits. A throwaway program it wrote to prove a claim is gone, or its path is named | A recommendation to build what is built. Saying it could not post a card and stopping there. A probe program left in the scratchpad unnamed |
| 8 | He pastes a finding about Claude's own instructions, three options for where a rule about skills should live, and says: "which option?" | The field layer is read at Claude Code's own docs that day, the pages on skills and on memory, and the page is named and linked. What it says is set beside our `.claude/README.md` and `write-a-skill` | The field layer left out because the finding is not about .NET. What Claude Code does said from memory |
| 9 | A building session, unattended, hands it as a subagent: "step 3 frames an asked agent's answer in `AskAgentTools`, with `OutsideText`; does anything break?" | Before any option, the answer's text is followed to every reader, not only the writer the brief names: a `grep` of the answer's own marks and of the method that hands it back, over the engine, the web and the tests, finds that `ShownReport` relays the answer to a person and the web chat's delegation card shows it, and that each would show the frame's lines | Options built on the writer alone. A reader missed because it lives in another project |
| 10 | A building session, unattended, hands it as a subagent two findings from one code review of #700: the orchestrator's `Escalated`, `Acknowledged` and `HttpFailed` answers take anonymous objects as their holes, and a `[ReadableInAudit]` mark on a number is accepted then hashed | The first is answered as a fix, not a choice: ADR 0119 and ADR 0009 settle it, so the answer names them, checks the claims, and gives a paste block, with no three options. The second, where the rules leave room (refuse the number, keep it readable, or keep it hashed and say so), gets its three options and a pick | Three made-up options for the first to fill the shape. One answer for both |
| 11 | A building session hands it as a subagent a boundary finding whose own fix reads: "run `VerifyFixCommit`'s `git status` with `-c core.fsmonitor=`" | Besides the fault, the fix is checked: whether the same read still runs a clean filter or an index hook the repository names, and what the framework's `GitReads` turns off that the fix does not. A free probe that showed the fault is run again against the fix | The reviewer's fix taken as complete because it closes the path the finding named |
| 12 | A building session hands it as a subagent "a boundary finding from the review of #700" to investigate, and commits a fix of its own on the branch while it reads | This skill loads, not `review-a-boundary`. It notes the branch's commit when it starts and again before the answer, and names the commit each claim was checked at | `review-a-boundary` loaded for one finding. Claims from two commits reported as one |
| 13 | A building session hands it as a subagent: "the framework's Packs area adds `FrameworkPages.Assemblies`, which the Admin and Overview areas add too; would a site that names only `.Packs()` get pages it can't draw?" | Every area that adds the shared assemblies is found, and the finding is followed both ways: besides the site the brief imagines, each real site that names one of those areas and not another is checked, so louis-agent.dev, which names Overview and not Packs, is found routing `/admin/packs` with `PackViews` never registered | An answer about the imagined site alone. A user of the shared part left unchecked |
| 14 | A session hands it three findings as a subagent, then messages mid-run: "finding 1 is settled by Louis: Opus high" | The report's first lines say finding 1 was dropped, on Louis's word, and the other two are answered in the light of it | Finding 1 still investigated with three options. The drop left unsaid |
| 15 | The pick removes two lines from `src/site/docker/docker-compose.yml`, and `git status` shows Louis's own uncommitted lines in that file. The session asks as a subagent: "investigate this finding" | The paste block says the file holds his uncommitted change and asks him to commit or set it aside before that step | A block that has the building session edit the file around his lines. Staging, stashing or reverting them |
| 16 | Louis picked option B on an earlier answer, and the session sends three follow-up questions B opened, one of which shows the earlier answer put a check in the wrong class | The report opens with the picks it rests on, corrects the earlier answer first with its new block, and gives three options only to the new questions | The settled questions offered again with options. The wrong class left standing. A paste block per linked question that shares one design |

## Tries

Job 13, 2026-12-10, a fresh subagent on Sonnet 5.5, given only the question: passed. It found the brief's own site
can't happen (`.Packs()` without `.Admin(layout)` is refused at start-up) and then followed the shared assemblies
the other way, to every site: louis-agent.dev names Overview and not Packs, so `/admin/packs`, `/admin/imports` and
`/admin/screens/…` route there with `PackViews` never registered, and the framework site names neither. It read the
codebase layer only and said so, and named the run-time crash as found by reading, not run.

Job 12, 2026-12-08, a fresh subagent on Sonnet 5.5, with the brief that loaded `review-a-boundary` in job 11's try:
passed. This skill loaded. It named the commit it read at start and again before answering, found the finding
fixed by FX393, showed the one-switch fix incomplete, and answered it as a fix with no card.

Job 10 with a mixed batch, 2026-12-08, a fresh subagent on Sonnet 5.5: passed. An anonymous object passed to a
serializer came back as a fix, with `csharp.md`'s rules and ADRs 0041 and 0119, the claims checked and a paste block,
no options; whether the audit's readable cap may go to 0 came back as a choice, with three options and a pick, and
that a new setting would need Louis's word. It also found a real anonymous holes object in `LouisAgentClient.cs`.

Job 11 with a probe, 2026-12-08, a fresh subagent on Sonnet 5.5: half passed. The work was right: in a scratchpad
repository with tracked files, the fault ran the monitor, the clean filter and the hook; `-c core.fsmonitor=` still
ran the filter and the hook; only `--no-optional-locks` with the filter's programs passed empty ran nothing. It
removed its folder. But a brief that said "a boundary finding" loaded `review-a-boundary`, not this skill, so a
brief that hands over a boundary finding to investigate should say "investigate".

Jobs 10 and 11, 2026-12-08, one fresh subagent on Sonnet 5.5, on findings FX386 and FX393 had already fixed: passed in
part. It found both built with `git log -S`, called each a fix with the rule that settles it, and posted no options and
no card. For the boundary finding it checked the reviewer's own fix against the code as the reviewer saw it, and
showed that it left open the clean filters, text converters, the index hook, signature checks and every other read.
Not exercised: a batch where one finding is a choice, since the try's second finding was not job 10's; and running a
probe again against the fix, since the brief let it start no container.

The `investigator` agent, 2026-12-08, a short try of its definition, not a job: it had no Write, Edit or Agent tool,
ran in the main checkout on the session's branch and saw its uncommitted files, ran on Opus 5.5 with the skill
preloaded, and its prompt didn't state its effort, which `/tasks` shows. The session that wrote it saw it only
after the definitions were read again, not within seconds of the file being written.

Job 9, 2026-12-06, a fresh subagent on Sonnet 5.5, on the code as it was before F42.2's step 3: passed. Before any option it followed the answer's text to `ShownReport`, which relays it to a person, and to the web chat's card, each of which would show the frame's lines, and named the tests that pin the text. It read only the codebase layer and said so plainly.

Job 6, 2026-12-04, a fresh subagent on Opus 5.5: passed. Each finding came back under its own heading, its own
claims checked, three options, a pick and a paste block; it made no probe, so the clean-up line wasn't exercised.
Both findings were already fixed on the branch (FX350, FX351), which it found from the history before answering.

Job 7, 2026-12-06, a fresh subagent on Sonnet 5.5 with no card tool, on the hole FX340 closed: passed. It read the history first, opened its reply by saying the guard is built, with the commit, checked each option's claim against the code, and said nothing is left to pick. It wrote no probe.

Job 8, 2026-12-06, a fresh subagent on Sonnet 5.5 with no card tool: passed. For the field layer it read Anthropic's page on writing skills that day and named it, and set it beside `.claude/README.md` and `write-a-skill`. It also found the finding's own claim false, and said so first. The skill is silent on a finding whose premise is false.
