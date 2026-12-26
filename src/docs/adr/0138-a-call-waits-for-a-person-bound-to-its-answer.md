# 0138. A call waits for a person, bound to its answer

**Status:** Accepted · **Date:** 2026-11-30 · **Recorded:** 2026-11-30 (F41.2, Louis's pick "one ADR covering all four
rules") · **Amended:** 2026-12-02 (F41.3.2, the draft's decision bound to its content, approved with its plan) ·
**Amended:** 2026-12-02 (FX305, a chat answers only to who opened it, Louis's pick "amend ADR 0138") ·
**Amended:** 2026-12-23 (CL72, how text reaches a terminal, the line approved by Louis) ·
**Amended:** 2026-12-23 (F206.1, a policy may ask every time, the line approved by Louis with its plan) ·
**Amended:** 2026-12-24 (FX444, a typed command only in the operator's own chat, accepted by Louis, "yes to all")

![0138 at a glance: the host's policy decides run, ask, ask every time or refuse; an answer binds to its call and records without running; a visitor approves nothing; every host answers through the same engine operations; a draft is decided by the version the person read; a chat answers only to who opened it](diagrams/0138-a-call-waits-for-a-person-bound-to-its-answer.svg)

## Context

Some tools do things a person should agree to first: a push sends commits to another machine, a shell command can
delete files, a shop's tool could place an order. Before F41.2 the engine ran every call the model made, and the only
thing a person approved was a skill the agent made, by typing `/approve`. Microsoft.Extensions.AI gives the pieces for
more: a function wrapped in `ApprovalRequiredAIFunction` stops the tool loop before it runs, and the loop resumes a
call once it sees an approval for it. But the library says plainly that it doesn't enforce the approval, which is the
caller's job, and its pieces leave every question of authority open: who decides which calls wait, what an answer may
reach, when a call actually runs, who may answer, and whether each host answers the same way.

F41.2 answered those questions one step at a time, by Louis's picks, and they turned out to be one contract. A policy
that asks is only safe if an answer reaches exactly the call it was given for. Binding is only worth something if
every host goes through it, so a typed command can't do what a button may not. And a visitor's chat, where nobody may
answer, needs a rule above every policy, or a site that forgets it leaves a question waiting forever. So the rules are
written down once, here, as one decision. It binds the framework: core, every host library, and every site and
program on them.

## Decision

Human approval is an engine-owned lifecycle, authorization and execution both, the same in every host. The host
supplies a policy, and core enforces its result.

- **The host's policy decides, and core enforces it.** Each turn, the engine asks the host's `IApprovalPolicy` about
  every tool, by the tool's declared effect (`ToolEffect`), its name and the turn's identity, and the policy answers
  run, ask, ask every time or refuse. A host names its policy on the builder, `Approvals(…)`. One that names none gets
  `AskBeforeDestructive`: anything that only reads, or changes without destroying, runs, and anything destructive, an
  undeclared tool among them, is asked about. A refused tool stays in the chat's list and answers each call with a
  refusal the model reads.
- **An approval authorizes only the exact call it answers.** A call to ask about ends the turn with a request and
  never runs before its answer. An answer names its request by id, and reaches only that request's call, with that
  call's own arguments; an answer to a request the chat never made, or one already answered, is refused.
- **Recording an answer never runs a tool.** Answering and going on are two operations: `AgentEngine.AnswerApproval`
  keeps the answer, and `StreamAnswersAsync` runs the turn the answers send, only once every request of the set has
  one. The approved calls then run once each, and the rejected ones are told to the model as rejected. A host that
  keeps its chats keeps the answers before any call they approve runs, on every path that sends them, and a call
  approved but cut off before its result was kept, by a cancel, a failure or a restart, is closed before the chat's
  next turn, never run again.
- **A set is resolved whole.** A new message before every request has its answer rejects the whole set, the answers
  already kept among them, and the model is told none was answered. Nothing waits half-decided into the next turn.
- **"Approved for this chat" is the same call again, and no more.** It covers a later call in the chat to the same
  tool with exactly the same arguments, and the engine answers such a call itself only within the message's
  tool-round limit, counted in rounds, so a model that repeats it can't run on alone; past the limit it is asked
  like any other. It counts only once its set goes on, and the history holds it, marked on the answer, so a set the
  person cancels leaves nothing standing and a chat brought back after a restart still remembers it; a set left half
  answered is asked again.
- **A policy may ask every time.** Such a call takes only "this once" or "no". The engine refuses "for this chat"
  from any host, and never answers the call from an earlier yes.
- **A visitor approves nothing.** The host marks a visitor's turn on its `TurnIdentity` once, from how the session was
  opened, never from a name, a demonstration flag or the screen, and a session another agent opens under it carries
  the mark. In such a turn core turns any ask into a refusal, whatever the policy, so no question waits for someone
  who may not answer it, and the answer routes refuse a visitor too.
- **Every host answers through the same engine operations.** The web chat's buttons, the CLI's question in the
  console and Rider's permission request all record through `AnswerApproval` and go on through
  `StreamAnswersAsync`; a skill the agent makes is decided through `DecideSkill`, which the chat's skill card and the
  typed `/approve` and `/reject` both reach, so no way in can do what another may not.
- **A person's approval of a draft is bound to the draft's content.** The decision carries the hash of what the
  person was shown, the hash is checked and the draft kept in one step, and a draft whose content differs is
  refused, never approved. A draft kept for one chat is used only while its content is the one kept.
- **A chat answers only to who opened it.** An approval is bound to its call, and the call to its chat, so the chat
  itself must be reachable only by its owner. Every route that takes a chat's id, its approvals, its skills and its
  budget among them, looks the chat up for its caller, and a chat that isn't the caller's is a 404, as for a chat
  that never was. The host's key reaches every chat; a signed-in person reaches the chats they opened; a visitor
  reaches a chat by the secret the API gave them as it opened, kept only as its hash. A chat opened from another, as
  an agent's ask is, takes its parent's owner.

**What a host may configure, and what it may not.** The policy is the host's: which tools run, which are asked about
and which are refused, for which identity. Everything else above is core's, and a policy can't reach it: an answer's
binding to its exact call, that recording never runs, the whole set, the remembered call's bounds, the visitor rule
and the shared operations. A custom policy that answers "ask" for a visitor's turn still gets a refusal; one that
answers "run" for a destructive tool is the host's choice, and its own risk.

Text from a model or a tool reaches a terminal only through the guard, and never as markup.

**A typed command counts only in the operator's own chat.** It never counts in a visitor's chat, and never in one that
an agent opened: there a line such as `/approve` or `/help` is words to the model, like any other message.

## Consequences

- A site gets the visitor rule with no code of its own, and a new host gets the binding and the set by calling the
  engine's operations; neither can forget them.
- A host's rule is one small class it can test, as the coding demo's `AskBeforePush` is, beside core's default.
- A tool's declared effect now changes what happens, not only what an MCP client is told, so a pack declares it with
  care: `AskAgent` is not destructive, since asking changes nothing itself and the asked agent's own calls meet their
  own gate.
- A visitor's chat can't use a tool its site's policy would ask about. A site that wants a visitor to do something an
  owner controls needs another way in, such as an owner's approval outside the chat, which is a later decision.
- A host that offers a decision about a draft must carry its hash from the announcement to the decision: the API's
  `skill_drafted` event gives it, the decide route refuses an approval or a keep without it, and the typed
  `/approve` takes it after the name, so a person who wants to approve reads the draft first with `/skills <name>`.
- A visitor's client keeps its chat's secret and sends it on every call to that chat, in the `X-Chat-Secret` header;
  a chat opened before the secret existed, or one whose secret is lost, can be read in the browser but not carried
  on. The ownership check comes before the visitor rule, so a stranger learns nothing, not even that the chat is a
  visitor's.
- Every host that streams a turn must handle the request at the turn's end: the API streams `approval_request`, the
  web chat draws a card, the CLI asks in the console and the ACP server asks Rider.

## Links

- The plans, with Louis's picks, as they stood when F41 closed: [F41, drafts and approvals](https://github.com/bosbevk/louis-agent/blob/f5e7eb261/src/docs/plans/F41-drafts-and-approvals.md),
  [F41.3, typed drafts](https://github.com/bosbevk/louis-agent/blob/f5e7eb261/src/docs/plans/F41.3-typed-drafts.md) and
  [F41.3.2, the skill as a typed draft](https://github.com/bosbevk/louis-agent/blob/f5e7eb261/src/docs/plans/F41.3.2-typed-drafts.md)
- How it works: [LouisAgent.Core](../projects/LouisAgent.Core.md), [LouisAgent.Api](../projects/LouisAgent.Api.md),
  [LouisAgent.Web](../projects/LouisAgent.Web.md), [LouisAgent.Cli](../projects/LouisAgent.Cli.md),
  [LouisAgent.Acp](../projects/LouisAgent.Acp.md)
- What was learned: [Human in the loop](../learning/16-human-in-the-loop.md)
- OWASP, [API1:2023 Broken Object Level Authorization](https://owasp.org/API-Security/editions/2023/en/0xa1-broken-object-level-authorization/)
- Microsoft.Extensions.AI: [tool approval](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai)

---
[Docs index](../README.md) · Related: [ADR 0033](0033-what-the-agent-writes-has-a-scope.md) · [ADR 0099](0099-the-guide-answers-without-a-sign-in-within-a-cap.md) · [ADR 0137](0137-a-host-composes-through-one-builder.md)
