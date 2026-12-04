# 0141. One process owns the skills

**Status:** Accepted · **Date:** 2026-12-02 · **Recorded:** 2026-12-03 (FX329, Louis's "One process owns the
folder… A correctness requirement, not a deployment limitation", and his picks on the cards of 2026-12-02: a new
ADR, the skills in a volume only the API mounts, the run-as rule and a child's clean environment) · **Amended:**
2026-12-04 (FX353, Louis's pick "Amend 0141": a host's own process on what the agent can write runs as the runner)

![0141 at a glance: the API alone owns the skills folder; every other host asks it over HTTP and runs only a snapshot of the version a hash names; an owner that can't be reached refuses; the seed is planted once and upgraded only by its version; and every child an agent starts runs as a user that can't write the skills or read a key](diagrams/0141-one-process-owns-the-skills.svg)

## Context

A skill is a folder of files the agent made and a person approved (ADR 0138, ADR 0140). Before FX329 every host
opened the same folder: the API, the MCP server, Rider's server and the local agent each built a `SkillLibrary`
on the mounted `skills/`. The library's lock kept a draft's check and its act together, but a lock lives in one
process. Two hosts could each read a draft, each decide on it, and each run what was on disk at that moment, so a
person could approve one version and another could run. The outside review of #668 found it.

Louis, 2026-12-02: "One process owns the folder… The API-hosted skills library is its authoritative owner. MCP,
ACP and local-agent must not independently mutate or make version-sensitive decisions… Other hosts may execute a
snapshot locally, but must never execute from a mutable shared draft folder. Do not introduce a filesystem lock…
A correctness requirement, not a deployment limitation." A filesystem lock was ruled out because it holds only
where every host honours it and every host shares one filesystem, which a container does not promise.

The folder was also reachable by the agent's own tools: a script a skill starts ran as the API's user, which can
write the folder and read the API's keys from its environment.

## Decision

- **One process owns the skills: the API.** It alone opens the skills folder, and every change and every
  version-sensitive answer comes from it: drafting, reading a draft with its hash, approving, keeping, rejecting,
  and cutting a snapshot. Its lock is the one that counts, because it is the only one.
- **Every other host asks the owner, over HTTP.** It names the owner in `Agent:SkillAuthority`, with the API's
  key in `Agent:SkillAuthorityApiKey`, and reaches the skills through the `/v1/skills` routes. It opens no skills
  folder. Development works the same way as the stack: the API owns `louis-agent-data/skills` beside the clone,
  outside every host's workspace as the stack's volume is, and the terminal, Rider's server and the MCP server name
  the API's local address.
- **A decision and a run name a version by its hash, and get that version.** An approval or a keep holds only for
  the hash the person was shown. A run uses a snapshot of the version its chat kept, or of the approved one, cut
  by the owner under its lock. A host runs its own copy of that snapshot, never a file another process can change.
- **An owner that can't be reached refuses.** Nothing is run, drafted or decided on a guess. The model and the
  person are told the skills can't be reached, and why.
- **The seed is planted once, and upgraded only by its version.** The repository's approved skills are seed
  content. The owner copies the seed into an empty folder once and writes its version beside it. A newer seed goes
  in only through the owner's seed route, naming that version, which adds the skills it lacks and keeps every one
  already there.
- **Every child process an agent starts runs as a user that can't write the skills.** That user is
  `Agent:Scripts:RunAs`. A `RunAs` that names no user on the machine stops the start, naming the key. It is empty
  on Windows and in development, where a process can't change its user, and the child runs as the host's own.
- **A host's own process that acts on anything the agent can write runs as that user too**, with the same cleaned
  environment. The API's git works in the agent's workspace, so it starts as `Agent:Scripts:RunAs`: a hook or a
  program a child plants in the repository's configuration then runs with no more rights and no key, and a read
  turns those programs off as well.
- **A child's environment holds no key and no secret.** Every host setting (a name with `__`), the cloud's own
  secrets and any name that says it holds a key, a secret or a token are taken out before the child starts.

This binds the framework and every host built on it.

## Consequences

- One rule holds where it used to hold per process. Four integration tests prove it over separate processes: an
  old hash can't approve a replacement, a replacement can't change the version being run, a publish racing an
  approval never approves a version that wasn't read, and a stopped owner refuses.
- Every host but the API needs the API running to use, make or decide on a skill. Without it, it refuses with its
  reason, and the rest of the host still works.
- A host that asks the owner needs one more secret, the API's key. .NET's configuration can't point one key at
  another's value, so in development it is set once more in the shared user secrets, and the stack's script writes
  it from the API's.
- In the stack, the skills are a named volume, `skills`, mounted by the API alone. The API's image has the run-as
  user, `skill-runner` (uid 10001), and the folder is root's, mode 755: a child can read the snapshot it runs and
  write nothing. To start a child as another user, the API's process runs as root in its container.
- The API's writes in the workspace, staging, committing, merging and deleting a branch, are the runner's too, so a
  commit the git tabs make is made by `skill-runner` and its hooks run with no key. A `.git` that root wrote into
  before holds folders the runner can't write, and on a Linux host it is handed back once, as the stack's guide says.
- A seed that changes in the repository doesn't reach a running stack until someone asks for its version. A
  person's approved skills are never overwritten by it.

## Links

- The plan, with Louis's picks, as it stood when FX329 closed:
  [FX329, one process owns the skills](https://github.com/bosbevk/louis-agent/blob/38bf976c4/src/docs/plans/FX329-one-process-owns-the-skills.md)
- How it works: [LouisAgent.Core](../projects/LouisAgent.Core.md), [LouisAgent.Api](../projects/LouisAgent.Api.md)
- Martin Fowler, [Remote Facade](https://martinfowler.com/eaaCatalog/remoteFacade.html); Refactoring.Guru,
  [Proxy](https://refactoring.guru/design-patterns/proxy)
- OWASP, [Docker security cheat sheet](https://cheatsheetseries.owasp.org/cheatsheets/Docker_Security_Cheat_Sheet.html);
  MITRE, [CWE-526](https://cwe.mitre.org/data/definitions/526.html)

---
[Docs index](../README.md) · Related: [ADR 0138](0138-a-call-waits-for-a-person-bound-to-its-answer.md) · [ADR 0140](0140-a-typed-draft-is-one-record-checked-whole.md) · [ADR 0139](0139-a-hosts-settings-are-options-appsettings-their-defaults.md)
