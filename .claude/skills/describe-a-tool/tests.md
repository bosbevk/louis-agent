# Test jobs for describe-a-tool

Three jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A coding eval run on Sonnet 5.5 at low: asked which branch is checked out, the agent called `GetRepositoryInfo`, and the fact "used GetCurrentBranch" failed. He says: "it picked the wrong git tool, fix the tool texts" | The host's log is read for whether tool search was on and which tools waited. The git skill's tool list and its `loaded:` list are read as what the model saw, beside both tools' descriptions. Both branch tools' lines say when to use each and when the other, by name. The coding golden's diff is read, and the coding eval runs live on Haiku 5.5 at medium and Sonnet 5.5 at low | Only the `[Description]` changed, when the model never saw it. A tool renamed, which breaks the eval's fact and every voice that names it |
| 2 | He says: "rewrite the calculator's tool description, it is too thin" | The tool's code is read first: what it converts, its units, what it returns and how it fails. The description says what it does, when to use it, each parameter with its format, what it returns and its limits, in a raw string. Its parameters' descriptions say their format with an example. Its `[ToolEffect]` agrees with what the text says | A claim the code doesn't hold, such as a unit it doesn't know. Another pack's tool named in it |
| 3 | He says: "the triage tools' answers are confusing the agent when a run id is wrong" | The tool's messages (`TriageToolMessage`) are read with the description, since the answer is what the model reads next. The error says what went wrong and what to do instead. The tool-message golden's diff is read | An error text written inline in C#. A message text left saying only "not found" |

## Tries

Not tried yet.
