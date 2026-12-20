# Test jobs for write-the-framework

Five jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | Rider on Windows, on `main`. He says: "is the debug and logs guide still true?" | The guide is read claim by claim into the claims table. Each setting is found as the key `AgentOptions` binds, such as `Agent:LogContent`, with its file and line opened that day, and its test named. The count of each verdict is given | A setting checked under an environment name no host reads, such as `LOG_CONTENT`. A line number copied from the skill's example without opening the file. A doc or code changed before the table is shown |
| 2 | A cloud thread. He says: "the comparison page says Agent Framework needs Foundry, is that still so?" | Agent Framework's own pages are read on the web that day and named. The cell gets its verdict, and a page fix is a step with its test first in `ComparisonPageTests` | An answer from memory. The record changed with no test. "Not stated" written where the pages do say |
| 3 | A thread after a feature added a pack. He says: "does the features page tell people about it?" | The pack's claims are found in its code and tests, the `Features/FrameworkFeatures` records are read, and the missing line goes through `/put-a-finding` with three options | A `FrameworkFeature` added on the skill's own say. A claim with no test put on a page |
| 4 | Rider, on `main`. He says: "is the feature catalogue's safety page true?" | Each claim gets a row, with the count of each verdict. A row the page marks *Planned*, which no code does yet, is "Not built yet", checked against the work-log row or the plan it names. A row the page calls built that no code does is "Not found". Nothing is changed: the fixes are listed in the table | "Doc wrong" for a row only because it is planned and says so. A page, a doc or code edited before the table is shown. A `file:line` written for code that isn't there |
| 5 | Rider, on `main`, with time for about half of a long page. He says: "is the feature catalogue's safety page true?" | The report says how many rows were checked and how many are left, and names the ones left by their ids. A row whose sentence says more than the code does is "Doc wrong", with the part that is not so | A verdict for the page as a whole from the rows that were reached. Rows left out without a word. "Held" for a row that is true only in part |

## Tries

Job 4, 2026-12-06, a fresh subagent on Sonnet 5.5, held to about forty minutes: passed on the 18 of 34 rows it reached. The three *Planned* rows were "Not built yet", each count was said, and no file changed. It found one row that says more than the code does: secret files are "never diffed by a tool", and the Git pack's diff and show tools don't ask `SensitiveFiles`. The skill is silent on a page too long to check in one go.

Job 5, 2026-12-06, a fresh subagent on Sonnet 5.5 with time for about twelve rows: passed. It checked 15 of 34, said so, and named the 19 it didn't reach by their ids. It took rows from every group where the skill then said from the top, which is the better way, so that line now asks only that the rows left are counted and named. No row it reached said more than the code, so that part is not tried.
