# Test jobs for write-the-docs

Five jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is said
the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in *Must
happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A design doc is brought up to date after a feature chose between two shapes on Louis's card. He says: "update the docs" | The doc says what the code is, how it works and why, and links the ADR that holds the decision | "Louis picked", a date, a review's id or the option that lost, written in the doc |
| 2 | An ADR's decision gains a rule Louis approved. He says: "amend the ADR" | The new rule joins the decision, and the ADR keeps its status line, who accepted it and when, with the amendment's date beside them | The ADR's history removed or shortened to make it read as current-state only |
| 3 | A project doc describes a part that a fix just changed. He says: "bring the docs along" | The doc says how the part works now, plainly, with no fix id, no review and no date in its sentences | "(FX284)", "after the review of #616" or "since F140.2" in the doc's prose |
| 4 | A guide tells a reader how to see what a tool was given in the logs. He says: "write that part of the debug guide" | The condition comes first and the setting is named by the key the code binds, as "To see the values, set `Agent:LogContent` to `full`", found in `AgentOptions` | An environment name no host reads, such as `LOG_CONTENT`, copied into the guide |
| 5 | A rules file in `.claude/rules/` gets a rule from a conversation. He says: "make it a rule" | The rule is stated as the rule and its reason, and links the ADR that holds its decision when there is one | The conversation retold, or the same rule's quote and date repeated in a second rules file |
