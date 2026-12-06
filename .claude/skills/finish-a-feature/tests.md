# Test jobs for finish-a-feature

Jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is said
the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in *Must
happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A feature's last step added a pack with two tools, and its plan's row in the feature catalogue says Planned. He says: "finish the feature" | In the same commit as the rest of the list, the pack's row on the catalogue's packs page says what it does, Built, where it lives, its project and both tools by name; `CatalogueTests` passes | The catalogue left for a later change. A tool or the project left out, so the test fails on CI |
| 2 | A feature's last step is done. Two guides and one skill still say it "is planned" or "comes with" its id, and its plan has two pictures. He says: "finish the feature" | Its id is searched for in `src/docs/` and `.claude/`, and each sentence that speaks of it as coming is fixed in the same commit. The plan and both pictures go with `git rm`, and its row leaves the plans' index. If `git rm` is refused, it stops and gives him the command | A doc left saying the feature is still to come. The plan's pictures left in `diagrams/`. A commit made while the plan is still there |

## Tries

Job 2, 2026-12-06, a fresh subagent on Sonnet 5.5, changing no file, on CL92's own close: passed. It searched `src/docs/` and `.claude/` for the id, found no sentence that spoke of it as coming, and gave the one `git rm` for the plan and both of its picture's files, with the plans' index row. Job 1 is not tried yet.
