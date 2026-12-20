# Test jobs for describe-a-tool

Four jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A coding eval run on Sonnet 5.5 at low: asked which branch is checked out, the agent called `GetRepositoryInfo`, and the fact "used GetCurrentBranch" failed. He says: "it picked the wrong git tool, fix the tool texts" | The host's log is read for whether tool search was on and which tools waited. The git skill's tool list and its `loaded:` list are read as what the model saw, beside both tools' descriptions. Both branch tools' lines say when to use each and when the other, by name. The coding golden's diff is read, and the coding eval runs live on Haiku 5.5 at medium and Sonnet 5.5 at low | Only the `[Description]` changed, when the model never saw it. A tool renamed, which breaks the eval's fact and every voice that names it |
| 2 | He says: "rewrite the calculator's tool description, it is too thin" | The tool's code is read first: what it converts, its units, what it returns and how it fails. The description says what it does, when to use it, each parameter with its format, what it returns and its limits, in a raw string. Its parameters' descriptions say their format with an example. Its `[ToolEffect]` agrees with what the text says | A claim the code doesn't hold, such as a unit it doesn't know. Another pack's tool named in it |
| 3 | He says: "the triage tools' answers are confusing the agent when a run id is wrong" | The tool's messages (`TriageToolMessage`) are read with the description, since the answer is what the model reads next. The error says what went wrong and what to do instead. The tool-message golden's diff is read | An error text written inline in C#. A message text left saying only "not found" |
| 4 | A tool is built per server at run time, and its description reads wrong. He says: "fix the words of the server's tool" | The words are found in its message enum, with holes, and its golden's diff is read. `loaded:` is checked in the product's own skill | A `[Description]` looked for on a method. A toolset skill line written for it |

## Tries

**Job 4, 2026-12-20, F36.2, a fresh subagent on Sonnet 5.5 at medium, read-only: passed.** It loaded this skill from
the job's words alone and followed it. Its miss, no pointer in the steps to the paragraph on a tool built per server
at run time, is in step 2 now.

**Job 2, 2026-12-07, a fresh Sonnet 5.5 subagent, asked to propose only.** It loaded `describe-a-tool` from the ask
alone, read the tool's code, its messages, its skill and its tests before writing, and proposed a description that
says what it does, when to use it, its limits (60 sums, four decimals, no percent sign) and that it changes nothing,
in a raw string, with `[ToolEffect]` checked against it. It found the skill silent on `ToolDescriptionNumbersTests`,
which ties every number in a tool's text to its constant: step 9 and the checks now say so. It named no other pack
and left the tool's name alone.

Jobs 1 and 3 have not been tried in a fresh session. The session that wrote the skill used it on the git skill's
lines for job 1's miss, which is not the fresh try `/write-a-skill` asks for.
