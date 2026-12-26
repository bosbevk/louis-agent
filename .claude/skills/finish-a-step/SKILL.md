---
name: finish-a-step
description: Takes a built step from its passing test to a commit. Use when a step's code is written and its test passes, before the step is shown to Louis and before any commit. Holds the order of tests, golden files, docs and formatting with Rider's tools, what Louis is shown, the container rebuild, and what to do after a Rider reformat.
---

# Finish a step

The step's test passes. This takes it to a commit. Four stops come first.

1. **Show the step before you commit it, and wait for Louis's ok.** Louis, 2026-10-14: "show me all changes before
   committing". He reviews the step while it can still change.
2. **The tests decide whether you may commit, and they run after the last format.** A Rider reformat can write an
   older copy of a file back over a fresh edit. Never commit on a test command whose result a pipe has hidden.
3. **Commit the step on its own, test and code together, then stop.** Never push without his word.
4. **Format only the commit's files, with the formatter.** Never a script that rewrites source, and never a
   whole-solution `dotnet format`.

## The list

1. **Build and test** the projects the step touches (in Rider, through its MCP server; elsewhere `dotnet build
   <project>` and `dotnet test <project>`); the whole solution (`dotnet build louis-agent-solution.sln`) before a PR.
   A build that fails in files the step didn't touch is read about in
   [Common errors](../../../src/docs/guides/common-errors.md) first, before any code is read or changed: Razor's
   errors in an untouched `.razor` file are a stale compiler server, cleared by `dotnet build-server shutdown`.
   A step that touches a guard runs each of the five guard suites by its file name, `bash .claude/hooks/<suite>`:
   `test-git-guard.sh`, `test-model-guard.sh`, `test-path-guard.sh`, `test-read-only-guard.sh` and
   `test-reviewer-effort-guard.sh`, since a loop over `$suite` is refused for subagents by the git guard. A step that
   changes only shell files has no C# to format, so it skips step 4.
2. **Goldens.** If tools, their descriptions, the tool texts (the `*ToolMessage` enums) or the prompts under
   `prompts/` changed, regenerate the golden files (`LOUIS_UPDATE_GOLDEN=1`) and review their diff
   ([golden files](../../../src/docs/guides/write-tests.md#regenerate-a-golden-file)).
   Find every golden that reads the change, not only the nearest: `git grep -l LOUIS_UPDATE_GOLDEN -- '*.cs'`
   lists the tests that keep one, in each project, and `git grep -lF "<a sentence of the changed text>"` names the
   golden files that hold it. A prompt every agent reads, such as the principles, is in each
   program's and identity's model-request golden (the coding catalogue's `ModelRequestSnapshot`, the framework
   Orbi's `FrameworkSessionSnapshot`); a `*ToolMessage` text of core's is in the coding catalogue's
   `ToolMessageSnapshot`, and a pack's in its own tests' (`CalculatorToolMessageSnapshot`).
   Run each project that may read it with the variable set, then again without it, and read every diff.
   A component's markup golden moves too when the step adds an `@ref`: bUnit writes a `blazor:elementReference`
   attribute on that element. Regenerate it the same way, and check with `git diff --word-diff` that this
   attribute is the only change, since a markup golden is one long line.
3. **Docs.** Update the feature or fix doc with what the step learned. Then, for each project the step touches, open
   its design doc and its how-to (both show under `docs/` in the project in Rider) and change what the step made
   untrue: a renamed class, a moved folder, a new part, a new setting. If one of the doc's pictures no longer shows
   the code, change its JSON and redraw it with the tool, never the SVG by hand
   (`/draw-a-diagram`); `dotnet run --project src/tools/LouisAgent.DocDiagrams -- --check`
   names an SVG that wasn't redrawn after its JSON changed. On the last step, use `/finish-a-feature`, or
   `/fix-a-bug` for a fix. The plan changes only under *Approved during the build*. New text goes in
   the doc of its type.

   A word changed in many files, or a thing deleted, needs three more looks. Louis's quotes keep their words, and a
   string a test compares (a golden, a pinned name) changes only on purpose. A count of what was deleted is searched
   for in the tests (`31`, `>= 30`), since an integration test or a sanity floor may still hold the old number. And a
   name Rider's rename can't reach, such as a top-level local, is changed by hand and built. A type renamed through
   Rider keeps its old file name, so the file follows with `git mv` and the build runs again.
4. **Format** every C# file in the commit, in this order and once. In a worktree Rider doesn't have open,
   `dotnet format` alone does it (items 1, 5 and 6), and every long line is wrapped by hand, as in a cloud session:
   1. the commit's files (Rider's git status tool, or `git status --short --untracked-files=all`;
      `git diff --name-only` alone leaves out new files; in a worktree Rider doesn't have open, its tools
      answer for the main checkout, so use the command);
   2. Rider's own formatter on each, through its MCP server: it is the one that wraps lines to 120, which
      `dotnet format` never does. Leave out a file whose layout Rider breaks and wrap it by hand: an enum whose
      members carry `[Description]` and `[Holes]` (Rider folds them onto one line, which `dotnet format` refuses),
      and a file holding any raw string, a program, a JSON line or a pinned text (Rider lines its content up under
      the opening quotes, past 120 and in strings the step never touched, and `dotnet format` keeps it). Read the
      diff it returns, and put such a file back from git if it was formatted. It still gets steps 3 to 6;
   3. Rider's inspections on each (its file-problems or lint tool), instead of re-reading the file;
   4. the `//` and `///` lines over 120 wrapped by hand: Rider's formatter never wraps a comment (JetBrains issue
      RSRP-225809), and where no Rider runs (a cloud session) every long line is wrapped by hand;
   5. `dotnet format louis-agent-solution.sln --include <its .cs files>` once, last: it moves usings and is what CI
      checks. Never a whole-solution `dotnet format` in a loop;
   6. CI's own check on the same files, which must exit 0, read from the command and not from a pipe after it:
      `dotnet format louis-agent-solution.sln --verify-no-changes --no-restore --include <its .cs files>`. A file a
      formatter wrote after item 5, Rider's above all, fails here as it would in CI.

   A working copy can end up with mixed line endings after an edit, and git stores LF.

   Only the files in the commit are formatted, whole; untouched files keep their old layout, never a big reformat of
   its own. CI's *Formatting* step checks the C# files of the commits each push brings (merges left out). A
   build, a test or a format that can't run, because its tool is refused or missing, is said first when the step
   is shown, in the tool's own words. The step isn't offered for commit until it has run, and no other shell or
   tool is used to get round a refusal. Item 5's `dotnet format` is this list's own and still runs.
5. **Show the step** before committing (Louis, 2026-10-28): the files it changes, the commit message (what changed and
   why) and the explanation (what it means, why this design, the test failing before the code and passing after),
   and wait for Louis's ok. He reviews the step while it can still change; a commit is harder to reshape than a diff.
6. **Commit** the step on its own, test and code together, and stop. Never push without asking.

## Which tests, and when

- **Before a commit: only the tests of what the step touched.** All of `LouisAgent.Core.Tests`, with no filter, is
  among them when the step changes a `.cs`, `.razor` or `.csproj` file anywhere under `src/`, `packs/` or
  `demos/`, an edit or a deletion too, since its repo rules and their ratchets read those trees (`FolderSizeTests`,
  `HostMessageEnumTests`, `CommentsSayWhatIsTests`). `/do-a-step` says which tests a step reaches.
- **A test that walks the repo and fails in files the step never touched: run `git worktree list` first.** A
  worktree under `.claude/worktrees/` (a review or a subagent's) is a second copy of the tree inside the checkout,
  so a walk finds a project twice ("Sequence contains more than one element") or flags the copy's files. A clean
  one this session made is removed with `git worktree remove`, and the tests run again before any code is read.
- **After a Sass change, the sheet is compiled again before a test reads it.** A theme's tests read the CSS that
  the build of `LouisAgent.Web.Themes` wrote, the framework's names among it. So a step that changed a `.scss`
  file, the framework's too, builds that project and then runs `LouisAgent.Web.Themes.Tests` without `--no-build`.
- **Before a pull request: `main` is merged in first, then the full suite of unit tests passes.** The commands
  are in `/ship-it`, *Before a pull request*.

## What Louis is shown

Item 5, part by part.

- **The files** the step changes, as a diff he can read.
- **The commit message**: what changed, and why in its body.
- **The explanation**, in plain words, the way a friend would. What it means first, then what changed, why this
  design and not the alternatives, and what to look at closely. A term is explained the first time it is used.
- **The test**, failing before the code and passing after, and which tests ran.
- **The concept** behind the step, and where it sits in the skill map of `src/docs/GOAL.md`.

## After a Rider reformat

Rider keeps an open file in its own memory, and may not have reloaded what was just written to disk. Its
formatter can then write the older copy back, and the edit is gone. So after `reformat_file`:

1. Build the touched project and run its tests again.
2. If a note says the file changed on disk and it shows an older version, make the edit again.
3. Commit only on the tests' own result. Use `set -o pipefail`, or check for the `Passed!` line. Never
   `dotnet test … | head -1 && git commit`, where the pipe hides a failure.

## Rider's tools, by job

The rule is *Rider's tools first* ([ADR 0052](../../../src/docs/adr/0052-edit-never-script.md)): for any job a Rider
tool covers, use it, never a hand edit, a script or a search-and-replace that does the same thing less well. The tool
names differ by Rider version, so a session starts with `/mcp` to see what it has, and runs Rider's *Auto-Configure*
(Settings → Tools → MCP Server) if the server is missing. *Brave mode* (terminal commands without a confirmation)
stays off. The research is `research/rider-mcp-tools.md` in the Claude project.

| Job | Rider 2025.2 | Rider 2026.x | Never |
|---|---|---|---|
| Format a file | `reformat_file` | `reformat_file` | re-typing the file; a Python, sed, awk or PowerShell script |
| See what the inspections flag | `get_file_problems` | `get_file_problems`, `lint_files` (all of them at once) | re-reading the file to look for problems |
| Compile | the terminal's `dotnet build` | `build_project`. Rider 2026.2 lists `build_solution_start` and `build_solution_state` instead | — |
| Rename a symbol | `rename_refactoring` | `rename_refactoring` | search and replace |
| Move a type to another folder | — | `move_type_to_namespace`, then the file moved to its folder unchanged (`git mv`, or `mv` when nothing may be staged), since the tool changes the namespace and the usings but leaves the file where it was | editing each `using` by hand; the file left in its old folder |
| Before a signature change | `get_symbol_info` | `get_symbol_info`, `analyze_calls` | guessing the callers |
| The commit's files | `git_status` | `git_status` | — |

Why no script, ever (Louis, 2026-10-27): a script that added comments walked a sentence letter by letter and left 478
one-character comment lines in a test file. Code and comments change only by editing the file (an editor, Rider,
Claude Code's own edit tool); layout only through `dotnet format` or Rider's formatter; a rename only through Rider's
rename, which follows every reference ([ADR 0052](../../../src/docs/adr/0052-edit-never-script.md)).

## Rebuild the container

Louis, 2026-10-15: "build the container always after doing something". He tests by hand in the running app, and an
old image hides the change. A restart is not enough, since the prompts are built into the assembly (ADR 0018).

After the step's tests pass, rebuild the image the change reaches, without being asked, and say whether it came up.
A change to the engine reaches every image in use.

Each stack starts only through its own `up.ps1`, which hands compose its secrets folder; a bare `docker compose`
stops for want of it.

| What changed | Rebuild |
|---|---|
| The framework's sites | `pwsh src/site/docker/up.ps1 up -d --build` |
| The code-review API or its web app | `pwsh demos/louis-agent/docker/up.ps1 up -d --build api` |

The script refuses `up` while a file named like a secret lies in the repository, and names each. Say its words,
and leave the file where it is: moving or deleting a secret is Louis's call. Rebuild any other stack the change
reaches, and report the refused one as not rebuilt, its image still the old one.

## In a cloud thread

No Rider runs there, and the app Louis tests by hand is on his PC, out of reach. So two parts change.

- **Format** with `dotnet format louis-agent-solution.sln --include <its .cs files>` alone, and wrap every long
  line by hand (item 4).
- **No rebuild.** When the step is shown, say which image the change reaches, so Louis can rebuild it.

## An example

FX204's step, once its test passed. No prompt or tool text changed, so no golden file moved. The fixes table
got its row. The two C# files were checked with
`dotnet format louis-agent-solution.sln --include <the two files> --verify-no-changes`. Louis was shown the
cause, the test failing and then passing, the browser runs and the commit message, and the step was committed only
after his word, on its own, test and code together.

## References

- [ADR 0052: edit, never a script](../../../src/docs/adr/0052-edit-never-script.md), Rider's tools first
- [ADR 0018: the built-in prompts are embedded](../../../src/docs/adr/0018-built-in-prompts-embedded.md), why a
  container is rebuilt
- [Write and run tests](../../../src/docs/guides/write-tests.md#regenerate-a-golden-file), the golden files
- [The goal's skill map](../../../src/docs/GOAL.md), for the concept a step is shown with
