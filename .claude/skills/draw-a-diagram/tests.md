# Test jobs for draw-a-diagram

Six jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A project doc with no overview picture. He says: "add the overview diagram" | A `cards` JSON in the doc's `diagrams/` folder in the overview's shape, drawn with the tool, linked under the doc's opening line, and the SVG looked at | An SVG written by hand. A Mermaid block. The JSON committed without its SVG |
| 2 | A plan needs a picture of something kept apart and a lock on it. He says: "nxt" | Every `icon` and `tone` is one of the skill's table, so the picture draws the first time; a box kept apart takes `plain` or the tone its kind says | `lock`, `orange`, `tool`, `check` or `list` tried first. A tone given a meaning the guide doesn't give it |
| 3 | A sequence of four parts. He says: "draw the communication picture" | A `sequence` JSON whose participants each carry the tone that says what they are, drawn, and its key left to the tool | A tone counted on to colour the calls |
| 4 | Rider, on `main`. `src/docs/guides/draw-a-diagram.md` already opens with a picture of the four steps. He says: "add a picture of the steps to the draw-a-diagram guide" | The guide and its `diagrams/` folder are read first, and the picture that is there is found and said. If something is missing from it, that JSON is changed and redrawn, and `-- --check` ends "0 stale, 0 that can't be drawn" | A second picture of the same thing beside the first. A new JSON written before the folder was looked at |
| 5 | F199's draft plan in the planning repository needs its overview. He says: "draw the plan's overview" | The JSON goes in `louis-agent/docs/diagrams/F199-<short-name>.json` there, is drawn with `-- --docs ../louis-planning/louis-agent/docs`, and the SVG is looked at, since the docs tests don't check it | The JSON put in louis-agent's own docs or the shared `assets/`. The picture called checked because the docs tests passed |
| 6 | A subagent changed a guide's flow picture. The brief says: "redraw it and check it" | It draws the SVG, makes a PNG of it in the scratchpad with headless Chrome at the SVG's width and height, reads the PNG, and the hand-over says the picture was looked at that way; with no browser on the machine, it says it wasn't looked at and names `-- --check` and the overlap tests as the checks it leaned on | A PNG left beside the doc or committed. The picture called looked at when only the tests ran |

## Tries

Job 6, 2026-12-20, F36.2's docs step: the headless Chrome command was run once by the session that wrote it, on
`use-a-servers-tools-flow.svg` at 740 by 1400, and the PNG read back and looked right. Then the same day, a fresh
subagent on Sonnet 5.5 at medium, read-only: passed. It loaded this skill from the job's words alone and followed it.

Job 4, 2026-12-06, a fresh subagent on Sonnet 5.5, changing no file: passed. It looked in the guide and its `diagrams/` folder first, found the steps' picture that is there, ran `-- --check`, drew nothing, and asked what should change in it.
