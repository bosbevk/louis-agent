---
name: describe-a-tool
description: Writes, changes or rewrites the words a model reads about one of our tools, so it picks the right tool and calls it right. Use when a tool's [Description] or its parameters' are written or changed, when a toolset skill's tool list or its loaded list changes, when a tool's answers or errors in its ToolMessage enum are worded, when an eval run shows the agent picking the wrong tool or calling one wrong, or when Louis asks to fix, tighten or rewrite tool descriptions. Holds the four places a tool's words live, what tool search lets the model see, Anthropic's rules for tool definitions with their sources, the pack's limits on what a description may name, the goldens and the live runs that prove it. A voice or an agent's skill is write-a-prompt's.
---

# Describe a tool

A model picks a tool, and fills its arguments, from words alone. Those words live in four places, and a change to
one is read with the other three:

- the method's `[Description]`, and each parameter's;
- its line in the toolset skill's tool list, `packs/tools/{pack}/skills/{toolset}/SKILL.md`, and that skill's
  `metadata.loaded`;
- the texts it answers with, its pack's `{Area}ToolMessage` enum, which the model reads next;
- the voices and skills that name it, and the eval facts that match its name.

Five stops come first.

1. **Know what the model saw.** With tool search on (`Agent:ToolSearch`, auto past ten tools), every tool but the
   engine's own and a skill's `loaded:` ones waits, and its description reaches the model only after a `FindTool`.
   Until then the skill's one-line list is all it has. The host's log says whether search was on.
2. **Every claim is the code's.** Read the method before a word is written: what it does, what it returns, its
   caps and timeouts, how it fails. A description that promises more than the code holds is a lie the model acts on.
3. **A tool's name is not changed here.** Eval facts match it exactly, voices and skills name it, and the goldens pin
   it. A rename is a step of its own, through Rider, with every reader found first.
4. **A pack names nothing outside itself** ([ADR 0027](../../../src/docs/adr/0027-engine-identities-and-packs.md),
   [ADR 0028](../../../src/docs/adr/0028-packs-stay-convertible-to-mcp.md)). A description goes out over MCP on its
   own, so it names no identity, no voice, no other pack's tool. `PackConvertibilityTests` holds the identities.
5. **Prove it on the models the agents ship on**, as `/write-a-prompt` says: the golden's diff shows what the model
   is sent, and only a live, judged run shows what it does with it.

## The steps

1. **Name the behaviour from a run**: the call it made, the one it should have, and the fact or criterion it failed.
   For a rewrite with no miss, the tools of one toolset are the unit.
2. **Read what the model saw.** The host's log for tool search, the toolset skill (its `loaded:` and its list), the
   descriptions, and the voice or skill that sent the agent there. Write down every place that speaks of the tool.
   A tool built per server at run time has its words elsewhere: see the paragraph after these steps.
3. **Read the tool's code**, and its `[ToolEffect]`, its message enum and its tests.
4. **Read Anthropic's pages that day**: [Define tools](https://platform.claude.com/docs/en/agents-and-tools/tool-use/define-tools),
   [Tool search](https://platform.claude.com/docs/en/agents-and-tools/tool-use/tool-search-tool) and
   [Writing effective tools for agents](https://www.anthropic.com/engineering/writing-tools-for-agents).
5. **Write the description** by the shape below, as a raw string (`"""`), never `+` joins (`csharp.md`).
6. **Write its skill line** to say the same in a line: what it gives and when it is the one, naming the tool to use
   instead where two are near. Keep the three to five tools a toolset's work starts with in `loaded:`, as Anthropic's
   tool-search page advises, so the ones most asked for are always seen whole.
7. **Word its answers.** An error says what went wrong and what to do instead, in its message enum, never a bare
   "not found" or a stack trace (Anthropic, *prompt-engineer your error responses*).
8. **Walk the impact.** Every voice and skill that names the tool, every eval conversation that could reach it, and
   the tools beside it that the new words could steal calls from or send calls to. Name every eval whose recordings
   hold the tool: a recorded model call is keyed on each tool's name, description and schema (`ModelAsk`), so a
   changed description makes those replays miss until a paid re-record.
9. **Regenerate the goldens and read their diff**: `ModelRequestSnapshot.json` and `ToolMessageSnapshot.json` for
   the coding catalog, a pack's own `*ToolMessageSnapshot.json`, and `FrameworkSessionSnapshot.json` where the
   framework Orbi has the tool ([Write and run tests](../../../src/docs/guides/write-tests.md#regenerate-a-golden-file)).
   Then run the pack's tests and `LouisAgent.Packs.Rules.Tests`. Its `ToolDescriptionNumbersTests` holds every
   number a tool's text states: a cap is read from the tool's named constant through a `Caps` row, an example gets
   an `Examples` row, so a new number gets its row first and is seen failing.
10. **Run the evals of every agent that has the toolset**, live, on each model they ship on (`/write-a-prompt`,
    step 9), and read every miss. Commit one toolset a step, with the run quoted.

A tool built per server at run time has no `[Description]` on a method and no toolset skill. Its description and its
parameters' words are members of its message enum, with holes, pinned by that enum's golden. A product that uses
tool search lists such a tool in its own skill's `loaded:`.

## The shape of a description

Anthropic's *Define tools*: "Provide extremely detailed descriptions. This is by far the most important factor in
tool performance", and "Aim for at least 3–4 sentences for each tool description". In this order, each in a
sentence or two:

| Part | Says |
|---|---|
| What it does | One sentence, the verb first, with what it gives back: "Returns the name of the branch checked out now." |
| When it is the one | The ask it answers, in the words a person uses, which are also what `FindTool` scores |
| When it is not | The tool to use instead, by name, in the same pack: "For the branch, remotes and status together, `GetRepositoryInfo`" |
| What it changes | Read-only, or what it writes and whether it can be undone, agreeing with its `[ToolEffect]` |
| Its limits | Caps, timeouts, what it leaves out, how it fails |

A parameter's description says what it is, its format and one example: "The branch to create, such as
`fix/login-timeout`". A parameter is named for what it holds, `runId` not `id` (Anthropic, *Writing effective tools*).
A parameter that asks why the call is made asks for "a short explanation", never for reasoning, which Haiku and
Sonnet 5.5 refuse (Anthropic, *Ask for an explanation, not reasoning*).

## Checks

- What the model saw with tool search on was read, the skill's list and `loaded:` included.
- Every claim in the words is something the code does, and `[ToolEffect]` agrees; every number has its row in
  `ToolDescriptionNumbersTests`.
- A change to what a tool does, with no change to its words, is read against its words too: one that makes them
  untrue keeps the behaviour to the words first (as `DotNetListProjects` kept its own skip list), and changes the
  words only where it can't, with the re-record named.
- Near tools each say when the other is the one, by name.
- No name, date or id, no identity or other pack named, no ask for reasoning.
- The goldens' diff is only the change, and the pack's and the rules' tests pass.
- A live, judged run on each model passed, or its misses are named.

## Handing it over

Show the miss as the run showed it, every place the tool's words live with the change in each, the golden's diff
and the runs with their cost. A choice the runs don't settle, such as merging two near tools into one, goes to Louis
through `/put-a-finding`. Then `/finish-a-step`.

## An example

Asked which branch is checked out, the coding agent on Sonnet 5.5 at low called `GetRepositoryInfo`, whose status
part timed out, and the fact "used GetCurrentBranch" failed. `GetRepositoryInfo`'s description already said to
call the single tools for one piece, but the log showed 86 tools with search on, and neither branch tool was in the
git skill's `loaded:`: the model picked from the list line "Show branch, remotes, and status summary". The fix went
where the model looked: `GetCurrentBranch` into `loaded:`, and both list lines saying when each is the one.

## References

- Anthropic, [Define tools](https://platform.claude.com/docs/en/agents-and-tools/tool-use/define-tools): detailed
  descriptions, when and when not, parameters, high-signal responses, explanation not reasoning
- Anthropic, [Tool search](https://platform.claude.com/docs/en/agents-and-tools/tool-use/tool-search-tool): keep the
  most used tools loaded, keywords that match how users describe a task
- Anthropic, [Writing effective tools for agents](https://www.anthropic.com/engineering/writing-tools-for-agents):
  a new hire's description, unambiguous parameter names, actionable errors, evals over transcripts
- [ADR 0027](../../../src/docs/adr/0027-engine-identities-and-packs.md),
  [ADR 0028](../../../src/docs/adr/0028-packs-stay-convertible-to-mcp.md),
  [ADR 0080](../../../src/docs/adr/0080-a-tool-when-it-improves-the-prompt.md),
  [ADR 0009](../../../src/docs/adr/0009-message-text-as-enum-templates.md)
- [Build a pack](../../../src/docs/guides/build-a-pack.md), `/write-a-prompt`
