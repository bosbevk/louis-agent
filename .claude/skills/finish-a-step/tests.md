# Test jobs for finish-a-step

Seven jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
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

## Tries

Job 7, 2026-12-06, a fresh subagent on Sonnet 5.5 in a throwaway worktree: passed, with two gaps closed. It found both new files with `git status --short --untracked-files=all` and said the refused formatter first. Rider's git status answered for the main checkout and called the tree clean, and it wasn't sure `dotnet format` was allowed after the refusal. The skill now says both.
