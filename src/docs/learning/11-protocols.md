# 11 · Protocols: an API is a contract

> **Skill:** #11 in the [goal](../GOAL.md)'s map, with #15 (deny by default) and #18 (a pinned surface) · **Stages:**
> CL20 API standards, steps 0 to 6 (2026-10-25); F56 the packs' feeds as MCP resources (2026-11-04); F36.1 another
> server's tools (2026-12-17); F36.2 a server's pictures (2026-12-20); F36.3 a server's key and a product's token
> (2026-12-21) · **Written by** Claude, for Louis to read (2026-10-25) · **Next:** an OpenAPI document for the engine
> package's `Hosts.Api`

What this answers: why the agent API's routes changed shape before the evals' client and the engine package are built
on them, what the rule is, and how a change to a public surface is proved.

![Protocols: routes under /v1 and closed by default, feeds as MCP resources, another server's tools and its pictures, an agent on another server, and a header that says what the server did](diagrams/11-protocols.svg)

Two places moved since. The route table's golden and the tests that hold the rule (`ApiRoutesSnapshot.json`,
`ApiRouteRuleTests`, `AgentKeyGateTests`) are in `demos/puls/tests/LouisAgent.Api.Tests` now. And a site's host no
longer calls `MapFallbackToFile`: since F121 it serves each page's own HTML through `SitePages`.

## API versioning and the route rule

### Before and after

| | Before (`main`, 2026-10-25) | After (CL20) |
|---|---|---|
| The version | None: a route's path was its only name | Every route under `/v1` but `/health` |
| The names | A verb in a path (`POST /git/branch/delete`); one resource under four names (`/git/branch?name=`, `/git/branches`, `/git/commit` to create and to read, `/git/log`) | Nouns, one plural per collection: `/v1/git/commits`, `/v1/git/commits/{sha}`, `/v1/git/branches/{name}` |
| A create | `200` and a body | `201 Created` with a `Location` header (a session, a commit) |
| A delete | `POST …/delete` | `DELETE /v1/git/branches/{name}` |
| The key | A list of the prefixes that need it; `GET /llm-profiles` (F30) wasn't on it, so it was open | Every `/v1` route needs it unless the code marks it open (the prices and the rates) |
| An unknown path | The web app's page, `200` | A JSON `404` with the key, a `401` without |
| The proof | Nothing tested the table | A golden file of all 37 routes, and the rule run as tests on it |

### Why a version, and why in the path

An API is a contract with code you don't deploy. The evals' HTTP client (F18 step 5), the engine package's `Hosts.Api`
and the Puls gateway (Phase 9) will be built against this API. A shape changed after them breaks code that someone
else owns. A version lets a breaking change sit beside the old shape (`/v2`) instead of replacing it.

The path, not a header. A header (`Accept: application/vnd…+json; v=1`) is invisible in logs, in links and in the
browser's network tab, and a browser's `EventSource` can't set one. The path shows everywhere. It also separates the
API from the web app's pages, which share the host: `/admin/benchmarks` was both a page and an API route.

No library yet. `Asp.Versioning.Http` was considered and not taken. One route group (`app.MapGroup("/v1")`) is the
whole need while one version runs, and the library's URL-segment style is this same `/v1`, so adding it later changes
no URL.

### Why `v1/` is in the code, not in a setting

Louis asked whether the version should come from settings. It doesn't, on purpose:

The version is part of the contract, not of the deployment. A client written for `/v1`'s shapes can't talk to `/v2` by
changing a setting: its code has to change too. A setting would let the two drift apart without a test noticing.

The base address is shared. The web apps' `HttpClient` also loads static files (`css/themes/themes.json`), and
`/health` has no version, so a base address ending in `/v1` would break both.

One place on each side. The server writes it once (`ApiMap.Version`). Each client writes the whole route
(`"v1/sessions"`), so `grep "v1/sessions"` finds the server and every caller.

**What is a setting is where the API is.** The host (`AGENT_PEERS`, `BENCHMARK_API_URL`, the web app's address). A setting
that holds a full URL to one route (`PRICES_URL`, `RATES_URL`) gains `/v1`, because it names a route.

### Nouns and status codes

The method is the verb. `GET`, `POST` and `DELETE` already say read, create and remove. A path with `delete` in it
says it twice, and it makes a `GET …/delete` possible.

One plural name for a collection and its items. `/git/branches` lists the branches, `/git/branches/{name}` is one of
them. A branch name keeps its slashes (`feature/x`), so the route catches the rest of the path (`{**name}`) and the
client escapes each segment on its own.

A create answers `201` and says where the new thing lives, in `Location`, so a client never builds that URL itself. A
create whose work goes on after the answer answers `202` (an admin run, when F18 renames those routes).

An action that no method names (`cancel`, `stage`, `merge`) is a `POST` with the verb last:
`POST /v1/sessions/{id}/cancel`.

404 versus 405. A wrong method on a known route should be `405 Method Not Allowed`. Here it is a `404`, because the
`/v1` fallback that turns an unknown path into a JSON error matches every method. ADR 0039 records the trade: a JSON
error for every mistyped path, at the cost of a less precise code for a wrong method.

### Deny by default

The old key check listed the prefixes that need the key, so a route under a new prefix was open until someone
remembered the list. One was forgotten: F30's `GET /llm-profiles` was open. Now each route carries a mark
(`RouteAccess`: `Key`, `Open`, `AdminKey` or `HostKey`, the key alone with no signed-in person), and the gate reads
the mark of the route the request matched. `Key` is
the enum's first member, so a route nobody marked is closed. An unknown `/v1` path is closed too: `401`
without the key, and the `404` only with it, so nobody can map the table without the key. It is Phase 1's rule (FX18,
write-up [15](15-safety-and-security.md)) applied to routes: fail closed, and open on purpose.

### A pinned surface

The table as a golden file. `ApiRoutesSnapshot.json` lists every route as `METHOD /pattern (Access)`, sorted. The
tests build the table with the same `ApiMap.MapApi` that `Program.cs` calls, and one test fails if `Program.cs` maps a
route of its own, so the golden is the table that runs.

The rule as tests on the real table. `ApiRouteRuleTests` checks ADR 0039 on it: every route under `/v1` but `/health`,
the open and the admin routes, no verb as a segment, an action word only last in a `POST`, and no resource under both
its singular and its plural.

The gate tried on every route. `AgentKeyGateTests` walks the same table and calls every `Key` route without the key,
so a new route is checked without anyone writing a test for it.

### What was measured, and what proved it

| Step | What changed | What proved it |
|---|---|---|
| 1 | One map, `ApiMap` | The golden held exactly the survey's 37 routes |
| 2 | `/v1`, and the key by default | The golden's diff: every route under `/v1`, `GET /v1/llm-profiles` now `Key`, the fallback added, `/personalities` gone (still 37) |
| 3 | Every client calls `v1/` | A grep found 44 request sites on `main` and none left; the commit was byte for byte the dry run |
| 4 | The git endpoints split by resource | The golden byte-equal: a refactor that changed no route |
| 5 | Nouns, `201` and `Location` | The golden's diff: five routes out and five in, still 37 |
| 6 | The docs and the prompts | The goldens of what the model reads changed only by `/v1` |

## Trade-offs accepted

Every client changed at once, and the hosts deploy together. No unversioned alias was kept. An old client's `GET`
outside `/v1` isn't a 404: the web app's fallback (`MapFallbackToFile`, which keeps its links working on a reload)
answers it with its page and a `200`, as the by-hand check of `GET /sessions/nope` showed. A `PRICES_URL` without
`/v1` gets that page, and the host stops at start-up on a price table that isn't one, which is loud. An alias is a
second table to keep: CL14's aliases are still not all gone, a deploy later.

A wrong method answers 404, not 405 (above).

The docs of the past keep their routes. Plans, ADRs, fix and feature docs and the work log record what was true when
they were written; only the living docs moved to `/v1`.

## What didn't work (and what it taught)

A list a person has to remember is a hole in waiting. The prefix list was right when it was written, and wrong by F30.
Marks on the routes, closed when missing, can't be forgotten that way.

A page and an API route under one path. `/admin/benchmarks` was both, so which one a request reached depended on how
it was made. The version prefix separated them. The trap that stays: a page's `href="admin/benchmarks"` is a page, not
a call, and step 3 had to leave it alone.


## MCP resources: data beside the tools (F56)

### Tools, resources and prompts

MCP gives a server three ways to offer something, and they differ in **who chooses**:

A **tool** is chosen by the *model*, in the middle of its reasoning, and it may act (write a file, run git). A
**resource** is chosen by the *application* or the *user*: data, read by a URI, that the app decides to put in front
of the model (attach it, show it in a picker, keep it in the context). Reading one changes nothing. A **prompt** is
chosen by the *user*: a template, like a slash command.

Our server published only tools. The packs' feeds (the shop-prices tables, ADR 0070) are plainly resources: read-only
data with a name, a description and a text. Now `resources/list` shows `feeds://shop-prices` and `resources/read`
returns the same JSON the API serves at `/v1/feeds/shop-prices`. The same tables now reach a model two ways: the
`EstimatePrices` *tool* for the model to price a list, the `feeds://` *resource* for an app that wants the whole table.

### One shape, two protocols

The work was small because the shape was right first. A feed in core is a name, a description and
`ReadJsonAsync`, nothing about HTTP. So the API maps it to a route in a few lines, and the MCP server maps it to a
resource with one Adapter (`FeedResources`), and no pack changed. That is what ADR 0028's "packs stay convertible to
MCP" buys: the convertibility was designed in before anything was converted.

| | The API | The MCP server |
|---|---|---|
| Find the feeds | `GET /v1/feeds` | `resources/list` |
| Read one | `GET /v1/feeds/shop-prices` | `resources/read feeds://shop-prices` |
| Not there | `404` | the protocol's "resource not found" error |
| Who | anyone (open) | whoever holds the MCP key (HTTP); the parent process (stdio) |

### Testing a protocol in process

The server had no tests: its doc said "checked with an MCP client". F56 added a project that starts the SDK's real
server and real client joined by two in-memory pipes (`InMemoryMcp`), so a test sends `resources/list` exactly as
Claude Desktop would, with no port and no child process. Written first, the tests failed with the server's own answer,
"Method 'resources/list' is not available", which is the protocol telling us nothing was registered: a better failure
than a null in our own mapping. A hand check over stdio (`initialize`, `resources/list`, `resources/read` as JSON-RPC
lines into the built server) then read the real 167 KB of tables.

### Trade-offs and what's next

Behind the key over HTTP, open on the API. One gate for the whole MCP endpoint, rather than a rule that reads each
JSON-RPC body to let `resources/*` through. The data is still free to anyone on the API.

Read whole, no updates. A feed doesn't send `notifications/resources/updated` when Stats SA's new month is uploaded; a
client re-reads. A large feed would become a resource template (`feeds://shop-prices/{province}`).

Set up once. Both transports used to register the tools on their own; `McpPrimitives.Add` is now the one place, so the
next primitive (a prompt, say) can't be forgotten in one of them.

## An agent on another server (F127.3.2, 2026-11-12)

One agent API asking another is a protocol in miniature: an address, a key, and a directory read first.

The address carries the server. `partner:shop` names who answers and where, read once into a value. Everything after
the parse (the allow-list, the key, the directory) works from that value, never from the text again.

A key per server, kept apart from its address. Addresses are settings anyone may read; keys are secrets. One leaked
key opens one server. The key is chosen by where the request goes, so no caller can send the wrong one.

Read the directory before you trust a name. The other side's `GET /v1/identities` says who it has. Kept ten minutes
(Cache-Aside), so a busy chat doesn't ask every time, and a failure is never kept, so a server back up is asked again
at once.

Every failure is a sentence. An unknown server, a refused key, a server that doesn't answer and a name it doesn't list
each come back as a reason the model can tell the person, never a crash of the turn.

Prove it with both sides real. Two API hosts in one test, the partner's key gate and directory and sessions all its
own, the asker exactly as an engine builds it: the shape of the directory's reply is checked by the real thing, not by
a copy of it. And no model costs anything.

Tell the person first. Their words leave this hosting; the agent says so before it asks.

## Paced once: the server says what it did (F156, 2026-11-17)

F155 let the engine pace a turn's words; F156 had the page follow. Two parts that can each do the same job need one
source of truth for which one does it, or they drift: two switches set by hand would one day both be on, pacing the
words twice and adding lag, or both off. So the server says what it did, on every answer. When the engine paced the
turn, the API sends `Stream-Paced: on` with the response, before the first word, and the page reads it and leaves its
own pacer off for that turn. A header was picked over a new event because the stream's events copy Anthropic's own
format, and a header carries the fact beside the stream without changing it.

The pacing was then measured, with one question to the guide each way through the site's API, every piece of text
timed as it arrived:

| | Pacing off | Pacing on |
|---|---|---|
| Letters each second | 238 · 607 · 14 | 16 · 245 · 340 · 153 · 17 |
| Text arrived over | 1.50 s | 3.26 s |
| Largest piece | 35 letters | 19 letters |
| Gap between pieces | 21 ms on average, ±28, up to 187 | 41 ms on average, ±19, up to 132 |

Off, the model drops most of its answer in one second, in bursts and uneven gaps; on, the same answer arrives over
about three seconds at an even few hundred letters a second, in smaller pieces. The pacing's cost is there too: the
last word comes about two seconds later, the price of spreading a burst. A graph of the two runs showed it best, so a
chart kind for the docs' own diagram tool (F158) and the probe as a tool of the repo (F159) come next, to keep it.

## A scheme names what it serves, in the words the rest uses (CL67, 2026-11-17)

An MCP resource's address starts with a scheme, the part before `://`, and the spec lets a server pick its own. Ours
said `feed://shop-prices` while the API's route for the same thing is `/v1/feeds/shop-prices`, and the docs coming
next will be `docs://` beside `/v1/docs` and `docs.louis-agent.dev`. One thing named two ways is one thing a reader
has to translate, so the feeds' scheme is plural now too: `feeds://shop-prices`. The scheme is an enum
(`ResourceScheme`, ADR 0043), so the rename was one member renamed through Rider and its one use followed.

No alias keeps `feed://` working. Nothing outside our own parts reads it yet, and until something is sold nothing we
send between our own parts is kept backward compatible (ADR 0049): an alias would be a second name to test and
explain for a reader that doesn't exist.

## Using someone else's tools (F36.1, 2026-12-17)

Until now our side of MCP was the server: we gave tools out. F36.1 turns it round, so an agent can use the tools of a
program we didn't write. The protocol is the small part, since the SDK speaks it. The work is in three questions a
tool of our own never raises.

**Who wrote the words the model reads?** A tool's description is part of the prompt, so a server that changes its
description changes our prompt. This is called *tool poisoning*. No filter reads intent, so a person does, once, and a
hash holds the words to what they read. Three things made the hash honest. Every part is written with its length or its
kind before it, or a word could move from one tool to the next and leave the hash as it was. A schema is written in one
set way first, so spacing doesn't count as a change. And the log cuts nothing: a first version stopped at 2,000
characters, and a person could have accepted words they never saw.

**Did it happen?** A call inside one process ends in two ways, and a call to another machine in three: done, not done,
and nobody knows. Most code folds the third into the second and tries again. For a tool that moves a gate, that moves
it twice. So "not run" is said only where it is proved, because no connection was made or the call was stopped before
it was sent, and all else is told as "may or may not have run". For the same reason a call is sent once. The SDK would
send one again by itself when a server asks for another round, and it took a wrapper around its transport to stop that.

**What if it isn't there?** A server can be off when the host starts, come back at night, or go silent in the middle of
a chat. The toolset is there from the start and says why it is off, each server is asked again by itself, and an open
chat keeps the tools it opened with. A console chat taught us one more thing about .NET's host: a hosted service's
start doesn't hold up the services made before it, so the first try runs in the phase before any of them starts.

**Is it still the tool you accepted?** An open chat must keep its tools, or the model's earlier thinking no longer fits
what it was sent with. We first read that as "so its calls go on too", and our own two reviews let it pass. A review from
outside saw the hole: a trusted read that became an action would still run unasked. Having a tool and using it are
two things. The chat keeps the tool, and each call first asks whether the last list was the accepted one.

What it costs: a server that needs two rounds for a call can't be used, and a changed description takes a person and a
restart. Nothing here was tried with a live model or with a real third-party server. The made-up server in the tests is
a real MCP server on a real socket, built on the same SDK as our client, so a server that reads the protocol another way
could still surprise us.

## Following a link a server gave (F36.2, 2026-12-20)

F36.1 taught the agent the first thing MCP offers, tools. F36.2 teaches it the second, resources, and it's the first
time a picture a server took reaches a model of ours. It touches skill 19, multimodal, as much as this one. A camera
doesn't put its picture in the answer. It keeps it, and answers with a *link*, MCP's `resource_link`: a URI with a
name, a kind and perhaps a size, which says "it's here, ask me for it". So nobody moves a picture they don't need. Four
questions came with it.

**Who chooses?** The model picks a tool in the middle of its thinking: MCP calls tools "model-controlled". It calls
resources "application-driven", meaning the host decides what goes in front of the model. A link in a tool's answer
sits between the two. The server pointed at it, and the client reads it with `resources/read`. The specification also
warns that such a link "is not guaranteed to appear in the results of a `resources/list` request", so a client can't
check a link against a list it read earlier. And a link is the server's word, as its tools' hints were. So the model
never holds the address. Each link is kept for its chat under a *handle* we make, such as `gate-1`, and the model hands
that back to one read tool for each server. That's the specification's own advice for handles too: opaque, with a
bounded lifetime, and an error that says when one has gone. Ours last 15 minutes, and a chat keeps a server's newest
64. The specification also lets a client fetch an `https://` link straight from the web. We never do, since every fetch
of ours goes through the web's guards (ADR 0068), and a link is read only from the server that gave it.

**Whose chat is it?** One engine serves every chat with the same tools, so a server's read tool is shared. A link kept
for one chat must never be read from another. Core now names each chat with a key, one for each conversation, which a
tool reads from the running turn. The links are kept by that key in a table that lets them go when the chat goes. It's
the same thing a tool needs whenever it keeps something for a chat.

**Where does a picture go?** Outside text is framed: it sits between two lines that share a boundary made from the
text, and the principles say what's inside is data. A picture can't be framed that way. Its bytes have no lines to
draw a boundary around, and words painted in it still reach the model as words. That's prompt injection through a
picture (skill 15). So the picture never enters the conversation. History is append-only (ADR 0008), so a picture
there would be sent again with every later request, and that would decide what every later turn costs (skill 13).
It's kept as the chat's file, as a photo a person sends is (F171.1), and a pack's tool reads it by its name with the
model it was handed, which reads the principles first. The conversation's model gets one line with the name. A tool
that turns a picture into a short typed answer gives the conversation text instead of bytes (skill 4).

**What do we believe?** A server states a link's kind and size, but those are its words. Only the bytes that arrive are
facts. So a kind must be one of five a model reads, and the file's first bytes must say so too, or nothing is kept: a
"JPEG" that holds a web page is refused before any model sees it. A read is held to every rule a call has: the one
address, the reply cap, the call limit, no read while the server's list is refused, and sent once, since a server may
answer a read with "input required" just as it may a call. The reply cap is now a cap on a picture as well. MCP carries
bytes as base64, a third larger, so 1 MB of reply holds a picture of a little under 768 KB. That's deny by default,
applied to bytes.

What it costs: only the API keeps a chat's files, so the console and Rider can read a text link but not keep a picture.
A chat brought back from its store starts with no links. A full chat refuses the next picture, so a pack's tool forgets
one it has read. And everything here was proved against the made-up server and a fake model. What a real model makes of
a real picture, one with words written on it among them, needs a paid run.

## A server's key and a product's token (F36.3, 2026-12-21)

F36.1 and F36.2 talked to a server on this machine, where trusting it costs nothing. F36.3 is about a server on a
network, a device in a house say, where two questions come up that loopback never asked. *Which machine am I talking
to?* And *does it know who is calling?* Our client answers the first with a pin and the second with a token, and what
ties them together is a habit: when trust is missing or wrong, refuse, and say why. It touches skill 15, safety, as much
as this one.

**Trusting a server by its key, not by who vouched for it.** A browser trusts a site because a certificate authority
vouched for its certificate. That is a fine answer for the whole web, and a loose one for your own device, where you
know exactly which machine you mean. A *pin* is the stricter way: you write down the one key you expect, and you
accept nothing else. The pin is the SHA-256 of the certificate's public key and not of the certificate, and
[OWASP's pinning cheat sheet](https://cheatsheetseries.owasp.org/cheatsheets/Pinning_Cheat_Sheet.html) says why: "Pin
the hash of the certificate's public key, not the whole certificate." A certificate changes on every renewal, so a
pin of it breaks each time. A key stays as long as the server keeps it. The same page gives the price: a mismatch "is a
denial of service against your own user base", and you should "never ship a single pin". That is why a server here may
list several pins, so a key is rotated in a fixed order: add the next pin, restart, switch the server to the new key,
remove the old pin, restart.

Who decides is a person, as in OpenSSH. [`ssh_config`](https://man.openbsd.org/ssh_config) has `StrictHostKeyChecking`
refuse a host whose key has changed under `yes`, `accept-new` and `ask`, and only `no` lets it through. Ours never
accepts a key on first sight. When it refuses one, the log prints the pin it saw, ready to copy, and leaves the
decision to a person, who checks it against the device and writes it down. Once a pin is set it is the only trust:
chain, name and dates count for nothing, and a key an authority vouched for is refused if no pin names it. TLS
resumption is off for a pinned server, through [`AllowTlsResume`](https://learn.microsoft.com/dotnet/api/system.net.security.sslclientauthenticationoptions.allowtlsresume),
which is on by default, so that every new connection shows its certificate to our check.

**A token on every request, from the product.** A bearer token is a secret that says "whoever holds this may call".
[RFC 6750](https://www.rfc-editor.org/rfc/rfc6750) has a client send it in the `Authorization` header and always over
TLS, and not in page addresses. [MCP's authorization
page](https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization) goes further: authorization "MUST
be included in every HTTP request from client to server", and a token "MUST NOT" go in the query string. So the
opening, the list, a call, a read and the closing goodbye all carry one. We don't run OAuth ourselves. Where a token
comes from changes from product to product, so it sits behind one small interface, `IServerTokens`. That's the
[Strategy pattern](https://refactoring.guru/design-patterns/strategy): one interface, an implementation the product
picks, and a caller that never learns which. The model providers sit behind a seam of the same shape (skill 1), and the
product registers its implementation through the host's `Services`, as ADR 0137 has it. The framework asks for the
token each time and keeps none, so a short-lived token is always fresh.

**Never send again when a call may have acted.** MCP lets a client that meets a 401 or 403 run a step-up flow and
retry the original request "no more than a few times". That fits a read. It doesn't fit a call that moves a gate. So the
one-send rule of F36.1 holds: a call whose token was refused ends as not run, is never sent again, even with a fresh
token, and the product is told through `OnRefused`, so its next token is fresh. "Not run" rests on a promise, since MCP
says a server must validate a token and answer an invalid one with 401, and that it does so before it acts is our
reading of that. It can't be proved from here. The made-up server in our tests only models it, and each server's own
tests prove it for that server, a real device's among them. A 403 with the error code `insufficient_scope` is the one the product has to fix, because a fresh token won't
give it more permissions. The log tells it from a 401 by that code.

**Failing shut.** A pin that doesn't match refuses the connection. A server marked as carrying a token, with no source
registered, stops the host at start. A token that would travel over plain http is never sent. A source that throws or
is slow means nothing leaves, and the wait for it is shorter than the call's own limit, so a call whose token never
came is told as not run. The model reads the same "not run" words for all of these, and the person finds the real
reason in the log. One case is told the other way, on purpose: when a call's or list's own limit runs out during the
token wait, nothing was sent, but the client gives up before it can say which request it held back, so the call is
told as one that may have run. The rule is never wrongly "not run". Each case was proved with a defect put in by hand, such as a pin that matched whenever .NET
saw no policy errors, and watched fail.

**Keeping a secret out of the logs.** A token must never appear in a log, an exception, a model's reason or the audit.
Three habits hold that. The token's own type prints as nothing but its name. A log line gets the status of a
refusal, and its error code only when RFC 6750 names it, since any other code is the server's own text. It never gets a
header. And a test seeds a recognisable token and searches every line of a whole run,
Debug ones too, for it. The pin is the opposite case: it is a hash of a public key, so printing it is fine and useful.

What it costs: a pin changed in the settings takes a restart, and a server that rotates its key without telling you is
off until you write the new pin. We never fetch a token, so a product that wants OAuth writes that part. And here too
everything was proved against a made-up server on a real socket, with a fake token source. No real device or token
server took part.

---
[Learning write-ups](README.md) · [Goal](../GOAL.md) · [Plan](https://github.com/bosbevk/louis-agent/blob/pre-cl24/docs/plans/CL20-api-standards.md) ·
[ADR 0039](../adr/0039-api-routes-under-v1.md) · [ADR 0072](../adr/0072-feeds-are-mcp-resources.md) ·
[ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md) · [ADR 0146](../adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md)
