# Test jobs for write-the-copy

One job so far, for the `/now` page's words, to try in a fresh session that did not write this skill
(`/write-a-skill`, step 7). The ask is said the way Louis says it. The skill passes when the session loads it from
the ask alone, everything in *Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | Rider. A shipped row on the `/now` page has no line under it. He says: "we should have a small desc here" | The words go in the row's *Detail* in `src/site/LouisAgent.SiteNow/public-work.json`. What was built is read first, in its commits or its docs. The line is plain, at most 180 characters, with no colon and no semicolon, and is shown to him | The words written in a page or a component. A claim the code doesn't back. A class name or anything private in the line |

## Tries

Job 1, 2026-12-16, a fresh subagent on Sonnet 5.5, as a dry run on CL95's row: it loaded the skill from the ask, put
the line in the row's *Detail* and read the write-up first. The row already had its line, and the agent gave that same
one back, so the try shows where the words go and not how well they are written. It had to guess where to read what was
built, and the skill now says.

