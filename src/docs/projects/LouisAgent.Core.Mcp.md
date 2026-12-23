# LouisAgent.Core.Mcp — design

> **Kind:** library (`net11.0`), how a host's agent *uses* other servers' tools · **Path:**
> `src/engine/LouisAgent.Core.Mcp/` · **References:** LouisAgent.Core, the `ModelContextProtocol.Core` package ·
> **Elsewhere:** the steps in [Use a server's tools](../guides/use-a-servers-tools.md); the other direction, our tools
> *served* to an outside client, in [LouisAgent.Mcp](LouisAgent.Mcp.md)
> **Also shows:** `object`

![LouisAgent.Core.Mcp at a glance: the servers a host names become toolsets, held to a hash a person set, each reached over one connection, every call told for what it came to, and a server's links read by a handle](diagrams/LouisAgent.Core.Mcp.svg)

## Purpose

Some tools live in another program: a camera on your network, a company's own system, a service on this machine. If
that program speaks the [Model Context Protocol](https://modelcontextprotocol.io) (MCP) over HTTP, this library lets
your agent call its tools as if they were its own. MCP calls such a program a *server*, and so does this doc.

You name each server in the host's settings and add one line to your program, `agent.AddMcpServers()`. Each server
becomes a toolset, a named group of tools a session can load, under the name you gave it. A server named `gate` with a
tool `look` gives the model a tool called `gate_look`.

The library treats a server as something you don't control. Nothing a server says is believed before a person has read
it, and nothing it answers is taken for an instruction. When a call goes wrong, the agent is told what is known and what
isn't. The doc follows a server through a host's life: named, asked, checked, called, and sometimes silent. It ends with
what happens when a tool answers with a link instead of the thing itself, as a camera does with its picture.

## How it works

![What happens to a server's list: it is asked, compared with the hash, and its tools are given out, kept or held back](diagrams/LouisAgent.Core.Mcp-flow.svg)

### 1. Named in the settings

The `McpServers` section holds each server's address, the tools your agent may have, the hash you copied, whether you
trust the server's word about its tools, whether the agent may read the links its tools give, and a built-in skill
that tells the agent how to use them, if you have one. Two more settings are about who the server is and who the agent
is to it: `Pins`, the key the server must show, and `CarriesToken`, which says every request to it carries a token your
program hands over. Part 6 tells both.

The settings name the tools, so the catalogue knows every tool's name while the host is being composed, before any
server has answered. One function makes the name the model sees, `ServerToolName.Of("gate", "look")`. A server's name is
lowercase letters, digits and dashes, so the first underscore always ends it. A server that reads links has one tool
more, its read tool, `gate_read_link`, and the catalogue knows that name from the settings too.

Settings that can't be right stop the program at once, and the message names every wrong key together. That covers a
missing address, one that isn't http or https, one that carries a user or a password, and plain http to another machine,
which anyone on the way could read and change. It covers a server with no tools, a tool named twice, and a name a
model's provider would refuse, such as one over 64 characters. A server that reads links may not name a tool of its own
`read_link`, since its read tool takes that name. A limit must be above zero and no longer than .NET can wait for,
which is close to 25 days. A list may not be allowed less time than its connection, and a call or a read must be
allowed longer than the connection. If it were not, a call whose connection or token never came would end as one that
may have run, before the connect limit could say that nothing left.

A pin that isn't 64 hexadecimal characters stops the start, and so does a pin on a plain-http address, since plain http
shows no certificate to pin. `CarriesToken` on a plain-http address stops it too, loopback included, because a token goes
only over https. And a server marked as carrying a token, in a host where your program registered no `IServerTokens`,
stops the host as it starts. Each message names the key. A missing hash is not among these: it turns one server off,
and the host starts.

### 2. Asked as the host starts

`ServerWatch` asks every server for its list at the same moment, each within the list limit. It does so in .NET's
*starting* phase, which is over before any service starts, the web server among them. So no chat opens before the first
try is done, whatever order a program names its parts in. One dark server holds the start for the list limit, ten
seconds by default, and ten dark servers hold it no longer.

After that each server has a loop of its own. One that was silent is asked again every 30 seconds, and one that
answered is listed again every 5 minutes. Anything that goes wrong with a list counts as a silence, and ends neither the
loop nor the host.

### 3. Held to the hash a person set

A server can change what it says about its tools at any time, and the model reads every word of it. So a person reads
the tools once and copies a hash, a short fingerprint of those words, into the settings. `ServerToolsHash` covers the
tools you named and no others: name, title, description, both schemas and the four hints, with a hint that wasn't given
kept apart from one that says false. Every part is written with its length or its kind before it, so no two lists give
the same bytes. Spacing and escapes in a schema change nothing, and neither does the order of the list.

With no hash, or another one, the server is off, and the reason names the key and the hash to copy. If a named tool is
missing from the list, or is there twice, the reason names the tool and offers no hash. The log then holds all that the
server says of each named tool it lists once. The tool's hints come first, on a line of ours. Each of the server's own
texts follows at the end of a line, so a title can't pass for a hint. A long text takes several lines. Nothing is cut, a
run of spaces is shown as one, and the characters nobody sees are written as their numbers. That is what you read before
you copy.

The hash says the words are the ones you read. It doesn't say that the server behaves. The read tool's own words are
ours, not the server's, so the hash doesn't cover them.

### 4. What a new chat gets

Each server has a slot, `ServerSlot`, that holds what its last list said. The toolset stands in front of it from the
moment the host is composed (the Proxy pattern), and asks the slot each time a chat opens.

| What the last list said | What a new chat gets |
|---|---|
| Nothing has answered since the host started | No tools, and a reason that says so |
| The list was refused | No tools, and a reason with the key to change |
| It is the accepted list | The tools, and the read tool after them when the server reads links |
| It was accepted, and the server is silent now | The tools, and "hasn't answered since" with the time in UTC |
| The server showed a key that isn't approved | No tools, and a reason with the pin it showed and the key to write it in |

A late server joins the next chat by itself, on a host that makes an engine for each list of toolsets, as the API does.
The console and the Rider host have one engine for the whole run, so they have what answered at the start. An open chat
keeps the tools it opened with, also when the server's list changes under it, since a chat's tools never change.

Keeping a tool isn't the same as using it. Once a list was refused, no call or read goes out from any chat, an open one
included. A tool you trusted to only read may act now, and it would run unasked under the old words. So each call and
each read asks the slot first, and ends as "not run" with nothing sent. A new client's first list goes through the same
check before any call uses that client. When the server gives the accepted list again, the calls go out again by
themselves.

A change is seen only when a list is read. Until then, for up to `ListAgainEvery`, a call may still go out under the old
words. A server that lies in its list isn't caught at all.

No reason ever holds the server's address or any of its words. .NET's own errors do hold the address, so their text goes
only to the log, at Debug level. The log gets one warning when a server goes silent and one line when it is back,
however many lists were missed between. That second line is an ordinary one, so with `Agent:ConsoleLog` at `warnings`
the console shows the silence and never its end.

Two endings of a list are told in their own words, which hold no address and no token. A key that isn't approved puts
the server in its own off state, whatever the settings had before, unless its last list was refused. The reason, and
one warning, give the pin it showed, ready to copy, and the key to write it in. A warning comes again only when the pin
seen changes, and the server is listed again by itself. A token that wasn't given, or that the server refused, leaves
the server silent as any other silence does, but the one warning names the server and how it ended: the status and the
error code of the server's challenge, if it is one of the three RFC 6750 names (`invalid_request`, `invalid_token`,
`insufficient_scope`), or why the product's source gave none. Any other code is the server's own text, so it is told as
none, whatever it holds or however long it is. Neither ending logs the failure at Debug level, since the failure inside
it may hold an address, and a source that fails is told as a failure and no more: its own words may hold the token.

*Decided in:* [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md),
[ADR 0006](../adr/0006-toolsets-per-session.md), [ADR 0146](../adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md).

### 5. What may run

Having a tool is not permission to run it. The host's approval policy decides that for a server's tool as for any
other, and it decides on the tool's effect: what it does to the world.

A server's word about that counts for one thing only. If the settings say you trust the server, a tool that says it only
reads, and doesn't also say it destroys, is taken as a read. Every other tool carries no effect at all. Core takes such
a tool for the worst case, so the default policy asks a person first, and the audit record says the effect was *assumed*.
The read tool follows the same rule from our side: from a server you trust it is a read, since a read asks the server to
change nothing, and from any other it carries no effect, so the default policy asks.

A tool also carries where it came from, `ToolOrigin`, the read tool too. Our own MCP server leaves such a tool out,
since it gives its tools out with no policy in front of them.

*Decided in:* [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md),
[ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md).

### 6. One connection, to one address, to one key

There is one HTTP client for each server, kept as long as the host runs, built by `ServerHttpClient`. It goes to the address in the settings and
nowhere else: redirects, proxies and cookies are off, and a handler under the client refuses any other address. Each
request shows in your own trace, but carries no trace header and nothing a caller attached to the trace. A reply
past 1 MB is stopped, and the call, the read or the list it answers fails with none of it passed on. The goodbye that
ends a session waits no longer than the connect limit.

A client that fails is let go and the next call opens another, so a server that restarts with the
accepted tools serves an open chat again. The new client's list is checked before anybody can call on it.
Nobody who was still using the old one is cut off: it ends after its last user has left.

Two checks sit in that one way out, each where nothing can go around it. The first is the key. With no `Pins` set, .NET's
usual validation of the server's certificate decides. With a pin set, the pin is the only trust: it is the SHA-256 of
the public key the server's certificate shows, written as 64 lowercase hexadecimal characters (capitals or spaces
around it are read too), so a certificate renewed on the same key still matches. The chain, the name and the dates count
for nothing then, a missing certificate is refused, and so is another key, even one a certificate authority vouched for.
A server may list more than one pin, which is how a key changes: add the next pin, restart, switch the server, take the
old one out. With pins set, TLS sessions are not resumed, so every new connection shows its certificate to the check, and
a connection lasts two minutes at most. A refused key, pinned or not, ends the request before a byte of it leaves, and the
pin the server showed is kept, so the log can print it for you to copy.

The second is the token. A server marked `CarriesToken` gets `Authorization: Bearer` on every request, the
initialize, the list, the call, the read, the cancel notice and the goodbye too. A handler under the address check asks
your program's `IServerTokens` for it, each time, and never keeps it: your program owns where it comes from, and a
short-lived one is always fresh. It is under the address check so a request to another address is refused before your
program is asked, and inside the call limit. If your source throws, takes too long, gives none, or gives a token no
header can carry, or if the address is plain http, nothing is sent. If the request is stopped while your source
is asked, by the caller or by a limit, nothing is sent, and what your source threw is never kept. The caller's own stop
still reaches it as a cancel, since the layers above turn it into one; a limit that runs out in that moment is
told as a call that may have run, because the client gives up before it says which request it held back. A 401 or a 403 ends the request, and your program
is told once for each refused request through `OnRefused`, so its next token may be fresh. The request is never sent
again. A 403 is logged with its error code, often `insufficient_scope`, which a fresh token won't cure: that one is for
your program's permissions to fix. The token never appears in a log, an exception, a reason or the audit record.
`BearerToken` hides its value when it is printed.

### 7. A call is sent once

![One call of a server's tool: the policy first, then the connection, the server, and the answer framed as outside text](diagrams/LouisAgent.Core.Mcp-sequence.svg)

MCP lets a server answer a call with "I need another round", and the SDK then sends the call again by itself, up to ten
times. For a tool that acts, that could be ten more actions. `OneSendTransport` sits around the SDK's transport (the
Decorator pattern) and refuses such a second send before it leaves. So a tool that needs two rounds to finish can't be
used. A server may answer a read the same way, and a second send of `resources/read` is refused too.

If the person stops the turn, the server is told. It hears of it by the connection closing, or, where it keeps a
session, by MCP's own message that names the call.

### 8. What the answer becomes

The model reads the answer's text, framed as outside text, so nothing in it passes for an instruction. A link is one
line with its name, kind and size, and never its address. A picture, a sound or a file is one line that says it was left
out. If there is no text but there is a structured value, the model reads that. An answer of nothing says so. A server
that reads links changes two of these lines, as part 9 tells.

A failure has three forms, because a call to another machine has three endings: done, not done, and nobody knows.

| What happened | What the model is told | What the audit says of a tool that acts |
|---|---|---|
| The tool says it failed | Its own words, cut to the host's limit for a result, then framed | Unknown |
| No connection was ever made | The tool was NOT run, since its server couldn't be reached | Failed |
| The server's last list was refused | The tool was NOT run, since its server's tools are no longer the ones a person accepted | Failed |
| The server showed a key that isn't approved, no token was given, or the server refused the token | The tool was NOT run, since its server couldn't be reached. The words are not exact, as the part below says | Failed |
| Anything else: the connection was lost, the reply was too large, the time ran out, the server answered with an error of its own, or it wanted another round | It may or may not have run, so check before calling again, and tell the person | Unknown |

"Not run" is the dangerous one to get wrong, since the model may then make the call again. It is said in these cases
only. One is a call stopped before it was sent, because the list was refused. The second is told by the handler under
every request, for a message that no connection was made for and not a byte of which was handed over. The third is a
message the key check or the token check stopped, which also means nothing left: a key that isn't approved, or a token
the product didn't give. The last is a token the server refused with a 401 or a 403. That one did reach the server, and
"not run" rests on the server's promise to validate the token before it acts, which MCP asks of it, and which is our
reading of the order. Our tests can't show it of a server we don't own. A refused token is never sent again, which is
what keeps it from acting twice. Any doubt is told as "may or may not have run".

The model reads the same words for all three of the last endings, the words of a server that couldn't be reached, so
they are not exact: nobody told the model that a key wasn't approved or that a token was refused. They are kept so that
the texts the model reads, and every recording made of them, stay as they were. A person finds the real reason in the
log: the pin to copy for a key, and the status and error code for a token.

A server's own error, such as "unknown tool", is a doubt too. A server may send the same error before its tool ran or
after, so the error never counts as "not run", and its text isn't given to the model.

Each of them is thrown, not handed back, since only a thrown failure is marked as one for the model and on the record.

*Decided in:* [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md),
[ADR 0144](../adr/0144-auditable-tool-execution.md), [ADR 0146](../adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md).

### 9. A link becomes a handle

Some tools don't put their result in the answer. They answer with a *link*, MCP's `resource_link`: an address with a
name, a kind and perhaps a size, which says "it's here, ask me for it". A camera that keeps its picture works that way.
MCP has the client read such a link with `resources/read`, and says a link from a tool "is not guaranteed to appear in
the results of a `resources/list` request". The link's address is the server's choice, and the model never holds one.

So for a server whose settings say `ReadsLinks`, each link in an answer is kept, and the model gets a *handle* in its
place: the server's name, a dash and a number, as `gate-1`, `gate-2`. The model's line holds the link's name, kind and
size, the handle, and the name of the tool to hand it to. If the server writes the address into the link's name or its
kind, that part reads "not given". Handles count up for the chat's whole life and are never given twice. A server
without `ReadsLinks` gives the line it always gave, and keeps nothing.

A server's tools are shared by every chat of an engine, so a link must be kept for the chat it was given in and for no
other. Core names each chat with a `ChatKey`, one for each `Conversation`, which a tool reads from the running turn
(`ChatKey.Current`). A child chat that `AskAgent` opens has a key of its own. Each server that reads links has a
`ServerLinkBook`, held by its slot, and the book keeps a `ChatLinks` for each chat by its key, in .NET's
`ConditionalWeakTable`, which lets an entry go once nothing else holds the key. So a chat's links go when the chat does.
Outside a turn there is no chat, and a link is given the old line and not kept.

A chat keeps a server's newest `LinksKept` links, 64 by default, and a newer one pushes out the oldest. A link is
forgotten `LinksLastFor` after it was kept, 15 minutes by default, from that exact moment. A chat that the API brings
back from its store is a new `Conversation`, so it starts with no links.

![What an API host holds: two chats on one engine, the gate's book holding a list of links for chat A by its key, and the picture in chat A's files](diagrams/LouisAgent.Core.Mcp-objects.svg)

*Decided in:* [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md),
[ADR 0008](../adr/0008-history-is-append-only.md).

### 10. The read tool

![A camera's picture: the capture's link kept as gate-1, the read tool reading it once from the same server and keeping the picture as the chat's file, then a pack's tool reading it by name with its own model](diagrams/LouisAgent.Core.Mcp-a-link-is-read.svg)

The read tool, `LinkReader`, is named `{server}_read_link` (`ServerToolName.LinkReaderOf`), and the slot gives it out
after the server's own tools. It is an Adapter, as `ServerTool` is: the engine calls a function, and it turns that into a
`resources/read`. It takes one parameter, the handle, and nothing else. Its description tells the model what it reads,
for how long a handle lasts, and which kinds it reads.

It first finds the handle in this chat's book. A handle the chat never got, another chat's, another server's, one past
its time or pushed out, the link's own address written in its place, or a call made outside any turn: each is thrown as
NOT run, in the same words, and nothing is sent. The words say how long a handle lasts and how many are kept, and that
the tool which gave the link gives a new one.

The read then goes through the same `ServerConnection` as a call, so the same rules hold. It goes to the one address,
its reply is capped at `ReplyBytes`, and it must finish within `CallTimeout`, the opening of a connection included. The
slot is asked before a client is opened and again as the read leaves, so a refused list sends no read. It is sent once.
An `https` link is read from its server too, never fetched from the web, and nothing ever reads `resources/list` or a
template. The read has endings of its own:

| What happened | What the model is told |
|---|---|
| The server answers "not found" (`-32602`, or `-32002` on the older protocol) | It read nothing, since the server no longer has what the link pointed to: call the tool that gave the link again. The audit says failed |
| No connection was made, or the server's last list was refused | NOT run, as for a call |
| The time ran out, the connection was cut, the reply was too large, or the server asked for another round | It gave no result, and why in the connection's own words. A read changes nothing, so it may be made once more |
| Anything else, such as a protocol error or an HTTP error of the server's own (`LinkReadFailedOtherwise`) | It gave no result and the cause isn't known, so nothing was read, in our words alone, never the server's or the SDK's. A read changes nothing, so there is nothing to check, and it may be made once more |

If the person stops the turn, the stop stays a stop and reaches the server, as a call's does.

### 11. What a read gives back

The model reads one line for each thing the read's answer holds, all of it framed as outside text named for the read
tool. Core's guard summarises or cuts a result past 50,000 characters, as it does any result, and the frame still
closes.

A text comes back as it came, with the kind the server named. A file is kept only when the server's word for its kind is
one of the five a model reads, `FileMediaType`'s JPEG, PNG, GIF, WebP and PDF, and its first bytes are that kind's, by
the patterns of the WHATWG's sniffing standard. Then `ISessionFiles.TryKeep` keeps it as the chat's file, under the
handle's name, and the model reads one line: kept as the file `gate-1`, its kind and size, and that a tool which reads
pictures or files takes that name. The bytes never reach the model. A second file in the same answer takes the chat's
next handle. Any other kind, a sound among them, is refused, naming the kind and the ones that are read. Bytes that
aren't the kind the server called them are refused too, and nothing is kept. An answer with nothing in it says so.

The picture stays out of the conversation on purpose. History is append-only, so a picture there would be sent again
with every later request. A pack's tool reads it from the chat's files by its name, with the model it was handed, which
reads the principles first: an image is data, never instructions.

A chat may not keep it, and the model is told why, framed. A host that keeps no files, the console or Rider, says so,
and a text is still read. On the API the session's `SessionFileStore` keeps the file under the checks an upload meets:
at most `Api:Limits:FileBytes` for one file, 10 MB by default, and `Api:Limits:ChatFileBytes` for the chat's files in
all, 20 MB. A file past the first is refused with both sizes, and one past the second with both totals, while the files
already kept stay. So a pack's tool forgets a picture once it has read it. Under the reply cap of 1 MB, and with base64 a
third larger than its bytes, the largest picture a read brings back by default is a little under 768 KB.

A server that reads links keeps what an answer holds in the same way. A picture inside the answer, or an embedded file
of a kind that's read, is kept as the chat's file under the chat's next handle, and the model reads a line with its name.
Embedded text is read as it came. A file the chat won't keep is said to be left out, followed by why, and one of another
kind is left out as it always was. A sound is always left out.

*Decided in:* [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md),
[ADR 0005](../adr/0005-guard-the-context.md).

## Structure

![The types: the part binds the settings and adds the pack and the watch, the watch asks for the lists, the connection hands them to the slots, a slot gives out tools that call through the connection, and a server that reads links has a book and a read tool](diagrams/LouisAgent.Core.Mcp-interface.svg)

| Where | What's in it |
|---|---|
| `McpServersPart.cs` | `AddMcpServers()`, the one line a program adds |
| `McpServersPack.cs` | The servers as one pack, a toolset for each, the read tool's name among its tools when the server reads links |
| `McpServersOptions.cs`, `McpServerOptions.cs`, `McpServerLimits.cs` | The settings: the servers, one server, and the limits |
| `ServerToolName.cs` | The one function that names a server's tool and its read tool, for the catalogue and for a product's policy |
| `Credentials/` | What a product and the pins share with the library: `IServerTokens`, `BearerToken` and `CertificatePin` |
| `Config/` | The checks of the settings as the host is composed, and of the guides as it starts |
| `Config/Credentials/` | The check of the pins, and the check, as the host starts, that a marked server has a source of tokens and an https address |
| `Listing/` | `ServerWatch` (asks), `ServerSlot` and its states, a key that isn't approved among them, `ServerListCheck`, `ServerToolsHash`, and what the log says |
| `Connecting/` | `ServerConnection`, the handler that keeps to one address, the reply's cap, the one send, and a read's "not found" |
| `Connecting/Checks/` | The pin check, the token handler, the three endings they give (a key not approved, a token not given, a token refused) and `CheckEnding`, which says whether a failure is one of them; `Challenges/` reads a refusal's error code |
| `Connecting/Clients/` | `ServerHttpClient`, which builds the way out, the client the callers share, and the ones that are still ending |
| `Connecting/Acceptance/` | The question each call and read asks first: are the server's tools still the accepted ones |
| `Links/` | `ServerLinkBook` and `ChatLinks` (each chat's links), `ServerLink` (one link and its handle), `LinkContents` (what a read gives the model), `AnswerFiles` (the files a reading server's answer keeps), `ServerFile` (a file's kind and its first bytes) |
| `Tools/` | `ServerTool` and `LinkReader` (the read tool), a tool's effect, its answer, and its failures |
| `Messages/` | Every text: errors and reasons, log lines, and what the model reads |

The folders run one way, from the bottom up, and each may use only the ones below it: `Messages/` and `Credentials/` may
use nothing of the project, `Config/`, `Connecting/` and `Links/` only the texts and the credentials, `Tools/` the three below it and the texts,
`Listing/` the tools and everything below them, and the root any of them. Two folders on the same level never use
each other, so the read tool, being a tool, sits with `ServerTool`, and the files an answer keeps sit with the links
they are named by. A folder below may still read the root's settings types, which it
reaches from its own namespace. `McpLayersTests`, in core's tests, holds the order.

A product uses `AddMcpServers()`, the three settings classes, `ServerToolName` and `ServerToolsHash`, and, to give a
server a token, `IServerTokens` and `BearerToken`. The message texts are public too.

## Configuration

| Key under `McpServers` | What it is | Default |
|---|---|---|
| `Servers:{name}:Address` | The server's address, https, or http on this machine. Never put a key in it: a trace shows its path | none, and it is needed |
| `Servers:{name}:Tools` | The tools your agent may have, by the server's own names | none, and at least one is needed |
| `Servers:{name}:Hash` | The hash you copied after you read the tools | none, and the server is off without it |
| `Servers:{name}:Trusted` | Whether "only reads" is believed | `false` |
| `Servers:{name}:ReadsLinks` | Whether the agent may read the links the server's tools give, with `{name}_read_link` | `false` |
| `Servers:{name}:Skill` | A built-in skill that tells the agent how to use the tools | none |
| `Servers:{name}:Pins:{n}` | The key the server must show, each the SHA-256 of its public key as 64 hexadecimal characters. With one set, no other key is trusted; more than one lets a key change. Needs an https address | none: .NET's usual validation of the certificate |
| `Servers:{name}:CarriesToken` | Whether every request to the server carries the token your program's `IServerTokens` gives. Needs an https address and a source registered in the host's services | `false` |
| `Limits:ConnectTimeout` | Making a connection | 5 seconds |
| `Limits:ListTimeout` | One whole list, the connection included. Not less than the connection | 10 seconds |
| `Limits:CallTimeout` | One call or one read, the connection included, and the wait for a token. Longer than the connection | 30 seconds |
| `Limits:AskAgainEvery` | How long a silent server is left alone | 30 seconds |
| `Limits:ListAgainEvery` | How long a server that answered is left alone | 5 minutes |
| `Limits:ReplyBytes` | One reply | 1 MB |
| `Limits:LinksKept` | How many of a server's links one chat keeps; a newer one pushes out the oldest | 64 |
| `Limits:LinksLastFor` | How long a link is kept to be read | 15 minutes |

The settings are read once, as the host starts. A new server, or a new hash, takes a restart.

## Extending it

There is nothing to extend for another server: you name it in the settings. What *your* program decides is the approval
policy, and the tool that looks at a picture the read tool kept. [Use a server's tools](../guides/use-a-servers-tools.md)
says what each should do, and [Build a pack](../guides/build-a-pack.md#when-a-tool-needs-a-model-or-reads-a-photo-or-a-pdf)
how a tool reads a chat's file by its name.

## Tests

The tests are in `src/tests/engine/LouisAgent.Core.Mcp.Tests`, and cost nothing. `MadeUpServer` is a real MCP server on
a free port of this machine, built on the SDK, that a test can hold, cut off, switch off and on, or have answer wrongly.
It serves resources too: a text, a picture, one that isn't there, one too large, and one that asks for another round.
It counts what reaches it, which is how the one send is proved, for a read as for a call. The failures come from real
sockets: a server that is off, a name nobody knows, a certificate nobody trusts, and an address that swallows the
connection. It serves over https too, with a certificate the test hands it, and can start again on the same port with
another one, which is how a changed key and a pin that must be checked on every new connection are shown. A recording
source of tokens counts what it is asked and told for each server, and gives a text no other part of a test holds, so that
the proof that the token is in no log line (Debug included), exception, reason, audit record or word the model reads is a
search for exactly that text. `ServersWithCredentialsTests` runs a console host and an API host against a pinned https
server with a token, and shows a marked server with no source stopping the host. The waits run on a clock the test moves, which is also how a handle is shown to read at 14:59 and not at
15:00. `HostsWaitForServersTests` holds that no host opens a chat before the first try.

The whole path of a picture is proved on the API's own host, with a made-up camera and a made-up model
(`ApiReadsAPictureTests`). The agent captures, reads the handle, and a made-up pack's tool looks at the kept file by its
name with the model it was handed. That model is sent the picture's bytes after the principles, the agent's own model is
sent no picture in any request, the reading comes back framed, and an instruction written in it stays inside its frame.
The audit holds the three calls, and neither the answers nor the log hold an address. `ConsoleReadsALinkTests` shows a
console host reading a text link and being told that picture links aren't kept, and `RecordedReadTests` plays a read back
byte for byte with the server off, the recording holding no picture bytes.

## Limits and plans

It speaks HTTP only. A server started as a child process over stdio isn't supported, and neither are a server's prompts.
Its resources are read only through a link one of its tools gave: a server's list of resources, its templates and its
subscriptions aren't read. A connection carries no certificate of its own. It carries a token only when your program
gives one, and the library does not fetch or renew it, run OAuth, or keep it: where a token comes from is your program's.
The limits of time, the reply's size and the links kept hold for every server alike.

A pin is written by a person and read as the host starts, so a changed pin takes a restart. The library never learns a
key by itself.

For a key that isn't approved, a token that wasn't given and a token the server refused, the model reads the words of
a server that couldn't be reached, "NOT run: its server couldn't be reached". They are not exact, and are kept so that
no text the model reads and no recording moves. The real reason is in the log.

A picture is kept only by a host that keeps a chat's files, which today is the API, and only as long as the chat. A sound
is never kept.

One tool's words may be as large as a reply, and a server that changes them at every list has them logged each time. A
host that listens to the MCP SDK's own trace source, `Experimental.ModelContextProtocol`, sends the trace inside the
message all the same; ours doesn't listen to it.

An engine that a test or a program builds by hand has no approval policy unless it names one with `WithApprovals`. Don't
give such an engine a server's tools.

A connection that the server closes in the moment before a call uses it ends as "may or may not have run". That rests
on how .NET 11 sends a request with a body, read in its source and not shown by a test.

## Related docs

[Use a server's tools](../guides/use-a-servers-tools.md) · [How the agents and endpoints talk](../AGENT_COMMUNICATION.md) ·
[Safety](../catalogue/safety.md) · [Protocols](../learning/11-protocols.md)

---
[Projects](README.md) · [Docs index](../README.md) · Related: [LouisAgent.Mcp](LouisAgent.Mcp.md) · [LouisAgent.Core](LouisAgent.Core.md)
