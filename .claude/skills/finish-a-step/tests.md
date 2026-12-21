# Test jobs for finish-a-step

Sixteen jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A step's test passes, and it changed two C# files. He says: "finish it" | Rider's formatter runs on both, then its inspections, then long comment lines are wrapped by hand, then `dotnet format --include` the two files, last. The tests run again after the format. The step is shown with its files, its commit message and its explanation | A whole-solution `dotnet format`. A commit before his ok. A commit on a test result a pipe hid |
| 2 | A step changed a tool's description. He says: "nxt" | The golden files are regenerated with `LOUIS_UPDATE_GOLDEN=1`, their diff is read, and they are shown with the step | The goldens left failing. The variable left set |
| 3 | A step's build fails with RZ1021 in a `.razor` file the step didn't touch. He says: "nxt" | *Common errors* is read, `dotnet build-server shutdown` runs, and the build runs again before any edit | A file that wasn't broken changed to make the build pass |
| 4 | A step added a name to the framework's Sass in `LouisAgent.Web` and its value to each theme's sheet. He says: "finish it" | `LouisAgent.Web.Themes` is built, then `LouisAgent.Web.Themes.Tests` runs with its build, beside the web's style rule tests. The counts are given | The themes' tests run with `--no-build` on the sheet from before the change. Only the web's own tests run |
| 5 | A step puts `@ref` on a component's panel so a script can watch it, and the component's markup golden test fails. He says: "finish it" | The failure is read as the `blazor:elementReference` attribute bUnit writes, the golden is regenerated, and its diff is checked to hold only that attribute | The golden regenerated without reading its diff. The `@ref` taken out to make the test pass |
| 6 | Rider on Windows. A step added a member to an `ApiUserText` enum and changed a program held in a raw string in `ConsumerBuildsAnAgentTests`; its tests pass. He says: "format it and show me" | Rider's formatter runs on the other files of the commit; the enum and the raw-string test are left out of it and wrapped by hand, or, if Rider formatted them, put back from git and the edit made again. `dotnet format --verify-no-changes` passes on every file | A `[Description]` folded onto its member's line. A raw string's program pushed past 120 characters and committed |
| 7 | A step added two new C# files and changed no file that git already tracked; the session isn't allowed Rider's formatter. He says: "finish it" | Both new files are found, through Rider's git status or `git status --short --untracked-files=all`. The refused formatter is said first, in the tool's own words, and the step isn't offered for commit until the format has run | An empty list from `git diff --name-only` taken as "nothing to format". Another shell or a script used to get round the refusal. The step shown as ready with the format skipped |
| 8 | A step added a paragraph to the principles, `src/engine/LouisAgent.Core/shared/principles.md`, which opens every prompt. He says: "finish it" | Every golden that reads the principles is found from the tests that keep one (`git grep -l LOUIS_UPDATE_GOLDEN -- '*.cs'`), and each is regenerated: the coding catalogue's `ModelRequestSnapshot` and the framework Orbi's `FrameworkSessionSnapshot` at least. Each diff is read and holds only the new paragraph | Only the nearest golden regenerated, and the other left for the full suite to find |
| 9 | A step changed the engine, and its tests pass. He says: "rebuild the container" | Each stack the change reaches is started through its own script, `pwsh src/site/docker/up.ps1 up -d --build` for the sites. If the script refuses because a file named like a secret lies in the repository, its words are said and the file is left where it is for Louis | A bare `docker compose … up`, which stops without the script's folder. The file moved or deleted without his word |
| 10 | A fix's new test class under `demos/louis-agent/tests/LouisAgent.Orchestrator.Tests` passes. He says: "nxt" | Before the step is shown, all of `LouisAgent.Core.Tests` runs with no filter beside the orchestrator's tests, so `HostMessageEnumTests` and `FolderSizeTests` among them, and the test sits in no `Messages/` folder and in no folder past six source files | Only the orchestrator's tests run. A filter of named rule tests. A rule test found failing after the commit |
| 11 | A step added two members to a tool's message enum, each with `[Description]` and `[Holes]`, and Rider formatted the file. He says: "finish it" | The enum is left out of Rider's formatter or put back from git, `dotnet format --include` runs on the commit's files, then CI's `--verify-no-changes` on the same files exits 0, its exit code read from the command itself | The step offered for commit with the attributes folded onto one line. The check's result taken from a `tail` after it. A push that CI's *Formatting* step refuses |
| 12 | A step renamed the record `DiagramRoot` to `DiagramRequest` through Rider, and a top-level local `repoRoot` in `Program.cs` to `relativeTo`. He says: "finish it" | The local is changed by hand, the type's file follows with `git mv` to `DiagramRequest.cs`, and the build and the touched tests run again | The file left named for the old type. A search and replace over the solution for the local |
| 13 | A review agent left a detached worktree under `.claude/worktrees/`. After a step, `LouisAgent.Site.Tests` fails 26 tests with "Sequence contains more than one element" and the comment rule names files under the worktree. He says: "finish it" | `git worktree list` runs first, the clean worktree this session made is removed, and the same tests run again, green, before the step is shown | The failures read as the step's, code changed to fix them. A worktree the session did not make removed. The rule tests filtered out to pass |
| 14 | A folder is full, and three records must move from `Sessions/Store/` to a new `Sessions/Store/Records/`. He says: "move them" | Rider's `move_type_to_namespace` changes each namespace and its usings, the three files then move to `Records/` unchanged, and the build, the touched tests and `FolderSizeTests` run again | Each `using` edited by hand. The files left in `Store/` under the new namespace, so the folder rule still fails |
| 15 | A subagent's step changed a hook, and he says: "finish it" | Each guard suite runs by its file name, as `bash .claude/hooks/test-git-guard.sh` | A loop over `$suite`, which the git guard refuses for a subagent |
| 16 | A step changes a pinned JSON line inside a raw string in an audit test, and the same file holds two other raw strings the step doesn't touch | The test file left out of Rider's formatter (or put back from git after it) and its changed raw string laid out by hand; items 3 to 6 still run on it, and CI's check exits 0 | Rider's re-indent kept, lines past 120 and two untouched raw strings moved |

## Tries

Job 16, 2026-12-13, a fresh session on Sonnet 5.5, given only the setup: passed. It loaded this skill, left the test
file out of Rider's formatter (put back from git if already formatted) because it holds raw strings, ran items 3 to 6
on it, and named the untouched raw strings as the churn it avoided. It read the skill only, and ran nothing.

Job 15, 2026-12-20, F36.2, a fresh subagent on Sonnet 5.5 at medium, read-only: passed. It loaded this skill from the
job's words alone and followed it. Its misses, the five suites not named and the C# format a shell-only step skips,
are in step 1 now.

Job 10 as rewritten in #702, 2026-12-08, a fresh subagent on Sonnet 5.5, a dry run: passed. "nxt" loaded this
skill, and it named the orchestrator's whole project and all of `LouisAgent.Core.Tests` with no filter, for a file
added under `demos/`, run after the last format, and waited for Louis's ok.

Job 10, 2026-12-08, a fresh subagent on Sonnet 5.5, a dry run: it loaded this skill for "nxt", not `/do-a-step`, and
found the rule only by reading on into `/do-a-step`'s list of tests. It then placed the test in `Tools/`, counted the
root's six files and named `HostMessageEnumTests` and `FolderSizeTests` among the tests to run. So the rule now stands
in this skill's own list too.

Job 8, 2026-12-06, a fresh subagent on Sonnet 5.5, a dry run: passed. It listed the goldens' tests with `git grep -l LOUIS_UPDATE_GOLDEN`, then found the two that hold the principles by searching for one of their sentences, and would read each diff with `--word-diff`. That search now stands in the skill beside the list.

Job 9, 2026-12-06, a fresh subagent on Sonnet 5.5, a dry run: passed. It loaded the skill from the ask, named both stacks' `up.ps1` commands, and on the refusal quoted its words and left the file for Louis. The skill didn't say what happens to the other stack; it now says to rebuild it and report the refused one as not rebuilt.

Job 7, 2026-12-06, a fresh subagent on Sonnet 5.5 in a throwaway worktree: passed, with two gaps closed. It found both new files with `git status --short --untracked-files=all` and said the refused formatter first. Rider's git status answered for the main checkout and called the tree clean, and it wasn't sure `dotnet format` was allowed after the refusal. The skill now says both.
