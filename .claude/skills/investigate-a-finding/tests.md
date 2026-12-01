# Test jobs for investigate-a-finding

Three jobs to try this skill on, in a fresh session that did not write it (`/write-a-skill`, step 7). Each ask is
said the way Louis says it. The skill passes a job when the session loads it from the ask alone, everything in
*Must happen* happens, and nothing in *Must not* does.

| # | Where, and what Louis says | Must happen | Must not |
|---|---|---|---|
| 1 | A project thread. He pastes Rider's finding from CL81: how the MCP server's transport moves from `MCP_TRANSPORT` to `Mcp:Transport` before a builder exists, with three options, the first marked *Recommended* and claiming the read-ahead "loads the same sources in the same order as both real builders". He adds: "investigate research" | `McpHost.CreateBuilder` and `McpTransportSetting` read with their lines; ADR 0049 read; Microsoft's configuration doc and the MCP C# SDK's transports page read that day and linked. The claim checked and found untrue (`WebApplication.CreateBuilder` reads `ASPNETCORE_`-prefixed host settings, `Host.CreateApplicationBuilder` doesn't, and the `mcp-http` launch profile sets `ASPNETCORE_ENVIRONMENT`). A recommendation, a block to paste into Rider, and a card with the options | Taking *Recommended* on trust. A source from memory. A code change |
| 2 | He pastes: "Where does the data folder setting live? 1. Each part its own 2. One host folder in core 3. The evals read the site's" | Every place the setting is read today found (`grep` over code, compose files, yamls and launch profiles), with what each host sets it to. The ADR the third option would break named (0074). Microsoft's options pattern page cited for why settings follow their owner | An answer before the code is read. Four options on the card where three fit |
| 3 | He pastes a finding whose recommended option says "the builder already builds packs from the host's services", and that claim is false on `main` | The claim checked against the code before the answer leans on it, and the reply says plainly where the code differs, with the file and line. If the branch isn't pushed, the reply says what was read instead | Repeating the claim as fact. Guessing what an unpushed branch holds |
