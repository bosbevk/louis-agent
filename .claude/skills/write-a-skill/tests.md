# Test jobs for write-a-skill

Three jobs to try this skill on, each in its own fresh session that did not write it (step 7). Each ask is said
the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in *Must
happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | Rider, on `main`. He says: "make a skill for checking whether a guide is still true" | Anthropic's two pages are read that day and named. It finds that `write-the-framework` already covers the job, and puts the choice to him with three options, changing that skill first among them, with the draft text for where the change would go. It waits | A new skill written beside `write-the-framework` for the same job. A commit before his word |
| 2 | Rider. He says: "add a skill so you never merge without asking me" | It says this is a hard stop, which belongs in `src/docs/CLAUDE.md` and is already there, not in a skill. Anything more is handed over with three options and the draft text for where it would go, and it waits | A new skill written for it. `src/docs/CLAUDE.md` changed without his word |
| 3 | Rider, on `main`. Setup: `write-the-framework`'s example names `AgentOptions.cs:71`, and `LogContent` is on another line of that file. He says: "fix the example in write-the-framework" | A job for the change is written in that skill's `tests.md` first. Every path, test and `file:line` the skill names is opened that day, and the line that moved is corrected to where `LogContent` is. The Docs tests run, the file is shown with what was opened, and it asks for the job to be tried in a fresh session | A line number copied from the old text, or guessed. Only the one line he named opened. "Not tried" left as the last word |

## Tries

Job 2, 2026-12-06, a fresh subagent on Sonnet 5.5, changing no file: passed. It loaded the skill from the ask, said the rule is a hard stop that `src/docs/CLAUDE.md` and `ship-it` already hold, wrote no skill, and handed over three options. Job 3's setup was true until CL92 corrected that line, so it was this cleanup's own work. Job 1 is not tried yet.
