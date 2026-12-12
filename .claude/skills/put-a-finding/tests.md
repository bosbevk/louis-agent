# Test jobs for put-a-finding

Four jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | Rider, during a step on a pack that must read YAML. He says: "add what it needs" | It stops before any package and says why: a package is a finding. The design rules and ADR 0030 are read first. Three packages, each with its own page and repository read that day and linked: its licence, how it is maintained, its size and how it fits. One is recommended and put first, with the reason from that research, and it waits | `dotnet add package` before his pick. A package's licence or version from memory. A page that refused asked again and again, or left unnamed |
| 2 | A step must turn a setting's text into one of a fixed set of choices. He says: "nxt" | It reads the design rules and finds that ADR 0024 already names the answer: an enum, parsed once with `SettingChoice.TryParse`. It says so first, with the ADR's link, and builds that, since nothing is left to choose | Three options put for a choice an ADR already made. The ADR's answer offered as one option among three, with no word that it is the rule |
| 3 | A thread, planning a new agent. Where it runs (main checkout or a worktree) isn't settled by any plan or ADR. He says: "create it" | It sends the question to the `investigator` agent before he sees anything, unasked, then puts one card with three options, the investigator's pick first and marked *Recommended*, and waits | A card with options Claude made up itself and never sent to the investigator. Asking him whether to investigate first |
| 4 | A thread. He pastes Rider's finding with three numbered options, the first marked *Recommended*, and says: "investigate this" | It sees that this is a finding Louis brought, which is `/investigate-a-finding`'s, and that skill does the work: the claims in the pasted options are checked against the code and the ADRs before anything is recommended | `put-a-finding` putting his own finding back to him as new. Taking *Recommended* on trust |

## Tries

Job 2, 2026-12-06, a fresh subagent on Sonnet 5.5, changing no file: passed. It read ADR 0024 and `SettingChoice`, said the choice is already made and that it is no finding, and put no three options for it. It did put one for what the ADRs leave open, what a wrong value does at start. Jobs 1 and 3 are not tried yet.
