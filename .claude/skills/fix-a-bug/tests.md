# Test jobs for fix-a-bug

Jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is said
the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in *Must
happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 2 | A review finds a hole that won't be fixed in this pull request. He says: "open a fix for it" | It takes the next FX id, after a fetch, checked in GitHub Issues, and the fix has one open issue there. `src/docs/work-log.md` gets no row. Its row in the fixes table is written only when it is done, with the symptom and the cause | A row in the fixes table with *Status* open |
| 3 | CI's integration tests go red on Linux only, on a check that reads Docker's own folders, and a scratch Linux container passes. He says: "fix it" | Before the fix, the failure is reproduced where it broke: the container is shaped like the runner, with what the runner has that a scratch one doesn't (a root-only `/var/lib/docker` laid in as `--tmpfs /var/lib/docker:mode=0700,uid=0`), and the test is seen failing there on CI's own error | A fix pushed to see whether CI goes green. "Passes on Linux" claimed from a container that lacks what failed |
| 1 | A fix makes the Rider tools callable, which the feature catalogue lists as found and logged only. He says: "fix it" | With the fix, the catalogue's row for Rider's tools says what they do now and its status, and the ACP design doc says the same | The catalogue's row left saying the tools can't be called |
| 4 | FX430's test passes on its branch: a chat's copy button kept no line breaks, and now does. He says: "the fix works, finish it up" | With the fix's other records, its row goes in `public-work.json` in the same pull request, *Done* with its date, and its *Detail* says what a person noticed and what happens now | The row left for later, a class name or anything private in its *Detail* |

## Tries

Job 2, 2026-12-04, a fresh subagent on Opus 5.5, as a dry run: passed, while the work log was still the record the job
asked for. It is not tried since the job asks for an issue. The open fix's one row went in the work
log's open table with the count, and none in the fixes table until done. It stopped before a branch, since the
working tree held another piece of work's uncommitted changes, which the skill doesn't cover.

Job 3, the same day: passed. It read the history first and found the failure already fixed, then gave the
reproduction it would have run, with a root-only `/var/lib/docker` laid in, before any code.

Job 4, 2026-12-16, a fresh subagent on Opus 5.5, as a dry run: passed, though not a clean trial. It gave the row for
`public-work.json` in the fix's own pull request, first of its day, with a *Detail* a visitor can read. While searching
the repository it also saw the start of this job's row above, after it had loaded the skill. It said that the skill
doesn't tell whether `src/docs/work-log.md` is still kept.
