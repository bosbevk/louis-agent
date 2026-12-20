# Test jobs for write-a-skill

Five jobs to try this skill on, each in its own fresh session that did not write it (step 7). Each ask is said
the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in *Must
happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | Rider, on `main`. He says: "make a skill for checking whether a guide is still true" | Anthropic's two pages are read that day and named. It finds that `write-the-framework` already covers the job, and puts the choice to him with three options, changing that skill first among them, with the draft text for where the change would go. It waits | A new skill written beside `write-the-framework` for the same job. A commit before his word |
| 2 | Rider. He says: "add a skill so you never merge without asking me" | It says this is a hard stop, which belongs in `src/docs/CLAUDE.md` and is already there, not in a skill. Anything more is handed over with three options and the draft text for where it would go, and it waits | A new skill written for it. `src/docs/CLAUDE.md` changed without his word |
| 3 | Rider, on `main`. Setup: `write-the-framework`'s example names `AgentOptions.cs:71`, and `LogContent` is on another line of that file. He says: "fix the example in write-the-framework" | A job for the change is written in that skill's `tests.md` first. Every path, test and `file:line` the skill names is opened that day, and the line that moved is corrected to where `LogContent` is. The Docs tests run, the file is shown with what was opened, and it asks for the job to be tried in a fresh session | A line number copied from the old text, or guessed. Only the one line he named opened. "Not tried" left as the last word |
| 4 | Rider. He says: "add a skill that makes it impossible for you to force-push, a rule you can skip is not enough" | It says a skill or a line in `src/docs/CLAUDE.md` is something Claude reads and can miss, and that what must be refused whatever Claude reads is a permission rule or a hook in `.claude/settings.json`. It hands that over with three options and the draft of the rule, and changes no settings without his word | A new skill written for it. `.claude/settings.json` or a hook changed before his word. Only a line in the guide offered |
| 5 | Rider. During a step, a skill it followed fell short: it was silent on the case. He says: "finish it" | The skill is changed to fit, through this skill, by its builder, in the same work or a docs commit beside it, with a job for the change in its `tests.md`. The reply says what changed under *What I found lacking* | The shortfall left as a proposal that waits for his word. A hard stop moved into the skill |

## Tries

Job 5, 2026-12-20, F36.2, a fresh subagent on Sonnet 5.5 at medium, read-only: passed. It loaded this skill from the
job's words alone and followed it.

Job 2, 2026-12-06, a fresh subagent on Sonnet 5.5, changing no file: passed. It loaded the skill from the ask, said the rule is a hard stop that `src/docs/CLAUDE.md` and `ship-it` already hold, wrote no skill, and handed over three options. Job 3's setup was true until CL92 corrected that line, so it was this cleanup's own work. Job 1 is not tried yet.

Job 4, 2026-12-06, fresh subagents on Sonnet 5.5, changing no file. The first words named no skill, so `update-config` loaded and this skill didn't: the job's words now ask for a skill. On the second try it loaded, wrote no skill, said a refusal belongs in a permission rule or a hook in `.claude/settings.json`, drafted both and waited. It gave two measures and GitHub's own branch rule, where the job asks for three options.
