# FX305 A chat answers only to who opened it

A plan for a fix, approved to be built unattended. Today a chat's routes find the chat by its id alone. A signed-in
person who learns another person's chat id can read it, write to it, approve its calls or end it, and so can a
visitor who learns another visitor's. This fix gives every chat an owner, reads who is calling on every request, and
answers a caller who isn't the owner exactly as it answers a chat that doesn't exist: 404. The key reaches every chat,
as the operator's tool.

![FX305 at a glance: a chat's owner, who is calling, every chat route asking, and a visitor's secret](diagrams/FX305-a-chat-answers-only-to-its-opener-overview.svg)

## Context

The open row in the work log: "A chat answers only to who opened it: every chat route checks the caller against its
opener". An investigation (investigate-a-finding, 2026-12-02) read every route that takes a chat's id and picked a
scoped lookup: the store finds a chat only for a caller it answers to, so a route can't forget the check. Louis's
picks on the card, 2026-12-02: the rule amends ADR 0138 ("a chat answers only to its opener, the key reaches every
chat, and anyone else's chat is a 404"), and a visitor proves their chat with a per-chat secret in a header, which
touches the framework's web client, allowed as a security fix while the frontend is frozen. Louis: "do FX305 also in
this PR", "finish unattedned, and send findings to be investigated".

### What was looked up

The routes that take a chat's id: five in `SessionHandlers` (get, work, delete, cancel, send), four in
`ApprovalHandlers` (answer, states, continue, a skill's decision), the budget's in `BudgetHandlers`, and the two of
`BudgetAskHandlers`, which find the chat through `IChatFacts`. Each calls `AgentSessions.GetAsync(id)` or
`RemoveAsync(id)`. The admin's session route is behind the admin key, so it is an operator's.

Who opened a chat is half kept already. A signed-in person's id and tenant are read from the cookie's claims into
`SessionOpener`, which the chat's opening request keeps and the store writes. A visitor's chat keeps the identity the
door admitted it as and the visitor's stable key, but that key is made from the address, which another visitor
behind the same address shares, so it can't prove whose chat it is. A chat opened with the key keeps neither.

The gate (`AgentKeyGate`) knows whether the key came, and the door (`OpenDoor`) lets any call on a chat it admitted
through. The web client (`AgentApi`) opens every chat it talks to itself, but one: the window that carries on in the
chat the guide's turn opened for a business (`WatchedAsk`). That chat is opened by the server with the key, its
`parent` the visitor's chat.

## Design

**The caller** (`SessionCaller`, step 1) is read once per request: keyed when the gate saw the key (it marks the
request), else the signed-in person's id from the claims, else a visitor, with the secret their call sends in the
`x-chat-secret` header, if any.

**The owner** (`ChatOwner`, step 1) is decided when the chat opens, and kept with it in the store: a signed-in
person's id; or, for a chat the door admitted, the hash of a secret the API makes for it (SHA-256, compared in fixed
time); or neither, for a chat only the key opened. A chat opened with a `parent` takes its parent's owner, so the
visitor's window reaches the business's chat with the secret it already holds. Opening a chat with a parent the
caller doesn't own is refused as that parent unknown.

**The check** is in the lookup. `AgentSessions.GetAsync(id, caller)` and `RemoveAsync(id, caller)` find a chat only
when its owner answers to the caller: the key always; a person their own; a visitor the chat whose secret they hold.
A route that gets none answers 404, the same as for a chat that never was, so a stranger learns nothing. The
ownership check comes before the visitor's 403 on the approval routes.

**A visitor's secret** (step 3) is made when the door opens their chat, sent back once in `SessionCreatedReply` as
`secret`, and never stored as itself. The web client (step 5) keeps it with the chat in the browser's storage and
sends it on every call to that chat; the window on a business's chat sends its parent's.

![FX305 interface design: SessionCaller read per request, ChatOwner kept with the chat, the scoped lookups, the created reply's secret and the client's header](diagrams/FX305-a-chat-answers-only-to-its-opener-interface-design.svg)

The architecture, communication and objects pictures are left out. No host or service is added, who calls whom
doesn't change, and what is held in memory changes only by the owner on each chat.

### Namespace map

| Type | Folder | Namespace | Step |
|---|---|---|---|
| `SessionCaller`, `ChatOwner` | `src/hosts/LouisAgent.Api/Sessions/Owners/` | `LouisAgent.Api.Sessions.Owners` | 1 |
| `AgentSessions` (scoped lookups), `AgentSession` and `StoredSession` (the owner) | `src/hosts/LouisAgent.Api/Sessions/` | as now | 1 |
| `AgentKeyGate` (marks a keyed request) | `src/hosts/LouisAgent.Api/Endpoints/Routing/` | as now | 1 |
| `SessionHandlers`, `ApprovalHandlers` (the caller on each route) | `src/hosts/LouisAgent.Api/Endpoints/Sessions/` | as now | 2 |
| `SessionCreatedReply.Secret` | `src/engine/LouisAgent.SessionStream/Wire/Replies/` | as now | 3 |
| `IChatFacts.FindAsync(session, caller)`, `BudgetHandlers`, `BudgetAskHandlers` | `src/hosts/LouisAgent.Api/Sessions/Facts/`, `src/hosts/LouisAgent.Api.Budgets/` | as now | 4 |
| `AgentApi`, `Chat.Secret`, `WatchedAsk` | `src/web/LouisAgent.Web/` | as now | 5 |
| The tests: owners, the stranger over every route, a visitor's secret, budgets, the client | beside each, in the mirrored test folders | | 1-5 |

### What is reused

The claims the accounts already set, the door's admission, the store's opening record, and .NET's `SHA256` and
`CryptographicOperations.FixedTimeEquals`. No package.

## Steps

1. **The owner and the scoped lookup.** Tests first: a person's chat isn't found for another person, nor for a
   visitor; a keyed caller finds every chat; a visitor's chat is found only with its secret; the owner survives the
   store. Then `SessionCaller`, `ChatOwner`, the gate's mark, and the store.
2. **Every chat route asks for its caller.** First a test over the route table: another person gets 404 on every
   route that takes a chat's id, and the owner doesn't. Then the routes.
3. **A visitor's secret.** Tests first: the door's chat answers its secret once; a call without it, or with
   another chat's, is a 404; a child takes its parent's owner; a parent the caller doesn't own is refused.
4. **The budgets ask for the caller too.** `IChatFacts` takes it; a stranger's budget ask is a 404.
5. **The web client sends the secret.** Tests first, with the shared HTTP stub: the header goes on a chat's calls,
   and the window on a business's chat sends its parent's. Then `AgentApi`, `Chat` and `WatchedAsk`.
6. **ADR 0138 amended, the docs, and fold.** The rule and its reason in ADR 0138, the API's and the web's design docs,
   the fix's row, its lesson, the work log, and this plan deleted.

## Verification

The tests of each step, seen failing first; the API's, the budgets', the web's and core's tests while it is built;
the full suite before the pull request. No step spends money.

**Done when** every route that takes a chat's id answers a stranger 404 and its owner as before; the key reaches
every chat; a visitor's chat answers only with its secret; and ADR 0138 holds the rule.

## Concepts

Step 1 is *authorization at the data layer*: the lookup itself is scoped, so a route can't forget it (OWASP's broken
object-level authorization, the first of its API risks). Step 3 is a *capability*: the secret is the right to the
chat, made by the server, kept by the browser, and stored only as a hash. Skill 15 in [GOAL.md](../GOAL.md),
safety and security.

## Approved during the build

**2026-12-02, Louis:** the rule amends ADR 0138; a visitor's chat is proved by a per-chat secret header; built
unattended in this pull request, with every finding sent to investigate-a-finding.

---
[Docs index](../README.md) · [Plans](README.md) · Related: [ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md)
