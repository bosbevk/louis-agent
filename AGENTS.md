# Project instructions

The main session orchestrates. For substantive domain work, use [specialist routing](.claude/skills/route-specialist-work/SKILL.md) and the local roles in `.codex/agents`. A delegated agent stays within its assignment and returns findings to the main session without delegating again.

Read the [development guide](src/docs/CLAUDE.md), [design rules](.claude/rules/design-rules.md) and [repository map](.claude/rules/repo-map.md) at the start of work.

Before working on a file, check the [scoped rules index](.claude/README.md#what-loads-with-a-kind-of-file) and read the matching rule files. Their `paths` headers define the scope.

Use the [skills index](.claude/README.md#the-skills) to find the procedure for the task. Read the original `SKILL.md` and resolve supporting paths from its directory.

The [Claude setup guide](.claude/README.md) points to the definitions of the builders, the product manager, the reviewers and the investigator. Each craft builds its own files, another craft reviews them, and the main session never writes the work ([ADR 0145](src/docs/adr/0145-each-craft-builds-its-own-files.md)). The [Claude settings](.claude/settings.json) point to its shell hooks, the five guards that hold each agent to its job among them. Codex runs none of them, so here the instructions alone hold that rule.
