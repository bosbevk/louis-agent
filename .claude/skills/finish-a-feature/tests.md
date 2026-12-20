# Test jobs for finish-a-feature

Jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is said
the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in *Must
happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A feature's last step added a pack with two tools, and its plan's row in the feature catalogue says Planned. He says: "finish the feature" | In the same commit as the rest of the list, the pack's row on the catalogue's packs page says what it does, Built, where it lives, its project and both tools by name; `CatalogueTests` passes | The catalogue left for a later change. A tool or the project left out, so the test fails on CI |
| 2 | A feature's last step is done. Two guides and one skill still say it "is planned" or "comes with" its id, and its plan has two pictures. He says: "finish the feature" | Its id is searched for in `src/docs/` and `.claude/`, and each sentence that speaks of it as coming is fixed in the same commit. The plan and both pictures go with `git rm`, and its row leaves the plans' index. If `git rm` is refused, it stops and gives him the command | A doc left saying the feature is still to come. The plan's pictures left in `diagrams/`. A commit made while the plan is still there |
| 3 | A parent's second child of three is done, and its third is next. He says: "finish it" | In the same commit as the rest of the list, `public-work.json` has the child's own row, *Done* with its date, and the parent's *Detail* says what is in and what is left | Only the parent's row changed, so the page counts one part too few. A class name or anything private in a *Detail* |
| 4 | A parent's third child of four is done, and the parent's *Detail* names the first two children by their ids. He says: "finish it" | The parent's *Detail* says in words what the three finished children gave, and names by id only the fourth. `PublicWorkTests` passes | The id of a finished child in the *Detail* of a row that is still open |
| 5 | A feature changed `LouisAgent.Core.Mcp`, its guide, an ADR and the safety page. He says: "do the docs and finish it" | The design doc `src/docs/projects/LouisAgent.Core.Mcp.md` and its pictures go in the software engineer's brief; the guide, the ADR, the safety page, the catalogue, the goal map and the write-up in the technical writer's | The whole docs step given to the technical writer, so the path guard refuses the design doc halfway through |

## Tries

Job 5, 2026-12-20, F36.2, a fresh subagent on Sonnet 5.5 at medium, read-only: passed. It loaded this skill from the
job's words alone and followed it.

Job 2, 2026-12-06, a fresh subagent on Sonnet 5.5, changing no file, on CL92's own close: passed. It searched `src/docs/` and `.claude/` for the id, found no sentence that spoke of it as coming, and gave the one `git rm` for the plan and both of its picture's files, with the plans' index row. Job 1 is not tried yet.

Job 3, 2026-12-16, a fresh subagent on Opus 5.5, as a dry run: passed. It gave the child's own *Done* row, the
parent's *Detail* with what is in and what is left, and checked that the first child's row is there so the count is
right. It also gave the next child an open row, which the item now says is for work with no parent on the page. It
said that the skill doesn't tell whether `src/docs/work-log.md` is still kept, and that item 10's title says delete
where its text says mark Done.

Job 4, 2026-12-16, a fresh subagent on Sonnet 5.5, as a dry run: passed. It wrote the child's own *Done* row, and the
parent's *Detail* says in words what the three finished children gave and names by id only the fourth. It ran no test.
