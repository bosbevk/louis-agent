# Add a skill

> **How-to.** Give the agent a skill: a folder with a `SKILL.md`, its parameters and one script, made by the agent in
> a chat or dropped in by you, and approved before every chat has it. **Elsewhere:** why what the agent makes waits
> for a person in [ADR 0033](../adr/0033-what-the-agent-writes-has-a-scope.md); a toolset's own built-in skill in
> [Change the engine](change-the-engine.md).

![A skill: a folder the agent makes or you drop in, a draft until you approve it, then every chat's](diagrams/add-a-skill.svg)

A skill is something the agent can do that no built-in tool does: count the words in a text, convert a currency,
check a file's shape. It is a folder in the skills folder, in the shape of the
[Agent Skills](https://agentskills.io/specification) standard. One program owns that folder, the API, and every other
program asks it for each skill ([ADR 0141](../adr/0141-one-process-owns-the-skills.md)). In a local run the folder is
`louis-agent-data/skills/`, beside your clone of the repository (wherever the API's `Agent:SkillsDirectory` points),
and in the compose stack it is the API's `skills` volume. Both sit outside the repository, so no program's workspace,
and none of the agent's file tools, reaches them. In a local run a script still runs as you, since
`Agent:Scripts:RunAs` is empty there. The skills that come with the repo, in `demos/louis-agent/skills/`, are its seed. The
agent reaches every skill through one tool, `UseSkill`: called with a name alone it reads the skill, and called with
the name and its arguments it runs it. This guide shows what goes in the folder, how the agent makes one, how you
approve it, and how you drop one in by hand.

## What goes in the folder

A skill's folder holds four things, and the agent's built-in standard, `write-a-skill`, holds it to each:

| File | What it is |
|---|---|
| `SKILL.md` | YAML front matter with the skill's `name`, its `description` and `metadata.script`, then a few plain lines saying what it's for, what it needs and what it gives back |
| `parameters.schema.json` | Its parameters, a JSON Schema object: each under `properties` with its type and description, and the ones a call must give under `required` |
| `scripts/…` | Its one script, a `.py`, `.ps1` or `.sh` file, at the path `metadata.script` names |
| `examples/example.json` | The call it was proved with, and its answer |

The name is a verb and what it acts on, in kebab case, at most 64 characters: `count-words`. It is the folder's name,
and the header says the same. The description says what the skill does and then when to use it, in the third person,
since it is what lists the skill to the model:

```
---
name: count-words
description: Counts the words in a text. Use it when the person asks how long a text is.
metadata:
  script: scripts/count.py
---
# Count words

Give it the text. It answers with the number of words, nothing else.
```

The script reads its arguments as one JSON object from stdin and prints its answer. It never builds a shell command
out of an argument, so a value can't become a command ([ADR 0004](../adr/0004-arguments-as-data.md)), and a call
whose arguments don't fit the parameters is refused before anything runs.

## How the agent makes one

![The agent makes a draft that waits for your answer; you approve it for every chat, keep it for its own chat, or reject it](diagrams/add-a-skill-flow.svg)

In a chat with the `skills` toolset, the agent reads the standard with `UseSkill("write-a-skill")` and calls
`CreateSkill` with the skill as one draft: its name, its `SKILL.md`, its parameters, its script and one example call.
`CreateSkill` proves the skill in a folder of its own first and keeps it only if the example runs cleanly. Otherwise
nothing changes, a draft of the same name already waiting stays as it was, and the answer says what to fix. A kept skill
is a draft, in `drafts/{name}/`, which git ignores. It waits for your answer, and no chat can use it until you give one:
`UseSkill` tells the agent it waits. You can approve it for every chat, keep it for the chat that made it and no other,
or reject it.

## Approve or reject it

1. Type `/skills` in the chat to see the drafts waiting, each with its short hash, the 8 characters that name the
   version waiting, and the call it was proved with, then the skills already approved.
2. Type `/skills {name}` to read the draft whole: its `SKILL.md`, its parameters and its script, under that hash.
3. Type `/approve {name} {hash}` to move the draft up a level, so every chat has it, or `/reject {name}` to delete
   it. The hash is the one `/skills` shows, or more of it; if the draft changed since you read it, the approval is
   refused and the draft waits, so you approve only what you read. The model can't do either: a person widens what
   the agent made. A host can also offer the same choice as buttons, with a third, keeping it for the chat that made
   it; each button carries the hash of the version its card announced, and the buttons and the typed commands are
   one decision, so a second one, typed or pressed, is refused the same way.
4. Carry on. The chat you typed it in is told on its next message, and every chat after lists the skill in
   `UseSkill`'s description.

## Drop one in yourself

Write the folder as above, straight into the API's skills folder, not into `drafts/`. Then ask the agent to run
`ReloadSkills`, which has the API read the folder again: `UseSkill` reaches the skill at once, and the next chat lists
it. Another program sees it within half a minute, when it next asks the API what changed.

To ship a skill with the repo, put its folder in the seed, `demos/louis-agent/skills/`, and raise the number in the
seed's `.seed` file by one. An empty skills folder is given the whole seed once, when the API first needs it. A folder
that already holds skills takes a newer seed only when you ask for it by its version, so nobody's approved skills are
replaced:

```bash
curl -X POST http://127.0.0.1:5081/v1/skills/seed -H "x-api-key: $KEY" -H "content-type: application/json" -d '{"version": 2}'
```

The API adds the seed's skills the folder lacks, keeps every one already there, and answers with both lists. A version
that isn't the seed's is refused.

## Which chats have skills

`UseSkill`, `CreateSkill` and `ReloadSkills` are the `skills` toolset, so only a chat that names it has them, such as
the coding agent's. A chat without it, such as a site visitor's, has none. An open chat keeps the tool list it started
with, because the model checks its earlier thinking against it; that is why a newly approved skill is listed from
your next chat, while `UseSkill` already reaches it in this one.

*Decided in:* F97.1, [ADR 0033](../adr/0033-what-the-agent-writes-has-a-scope.md), [ADR 0004](../adr/0004-arguments-as-data.md), [ADR 0141](../adr/0141-one-process-owns-the-skills.md).

---
[Guides](README.md) · [Docs index](../README.md)
