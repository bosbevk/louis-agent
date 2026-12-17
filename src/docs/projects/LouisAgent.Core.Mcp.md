# LouisAgent.Core.Mcp — design

> **Kind:** library (`net11.0`), how a host's agent *uses* other servers' tools · **Path:**
> `src/engine/LouisAgent.Core.Mcp/` · **References:** LouisAgent.Core, the `ModelContextProtocol.Core` package ·
> **Elsewhere:** the steps in [Use a server's tools](../guides/use-a-servers-tools.md); the other direction, our tools
> *served* to an outside client, in [LouisAgent.Mcp](LouisAgent.Mcp.md)

![LouisAgent.Core.Mcp at a glance: the servers a host names become toolsets, held to a hash a person set, each reached over one connection, and every call told for what it came to](diagrams/LouisAgent.Core.Mcp.svg)

## Purpose

Some tools live in another program: a camera on your network, a company's own system, a service on this machine. If
that program speaks the [Model Context Protocol](https://modelcontextprotocol.io) (MCP) over HTTP, this library lets
your agent call its tools as if they were its own. MCP calls such a program a *server*, and so does this doc.

You name each server in the host's settings and add one line to your program, `agent.AddMcpServers()`. Each server
becomes a toolset, a named group of tools a session can load, under the name you gave it. A server named `gate` with a
tool `look` gives the model a tool called `gate_look`.

The library treats a server as something you don't control. Nothing a server says is believed before a person has read
it, and nothing it answers is taken for an instruction. When a call goes wrong, the agent is told what is known and what
isn't. The doc follows a server through a host's life: named, asked, checked, called, and sometimes silent.

## How it works

![What happens to a server's list: it is asked, compared with the hash, and its tools are given out, kept or held back](diagrams/LouisAgent.Core.Mcp-flow.svg)

### 1. Named in the settings

The `McpServers` section holds each server's address, the tools your agent may have, the hash you copied, whether you
trust the server's word about its tools, and a built-in skill that tells the agent how to use them, if you have one.

The settings name the tools, so the catalogue knows every tool's name while the host is being composed, before any
server has answered. One function makes the name the model sees, `ServerToolName.Of("gate", "look")`. A server's name is
lowercase letters, digits and dashes, so the first underscore always ends it.

Settings that can't be right stop the program at once, and the message names every wrong key together. That covers a
missing address, one that isn't http or https, one that carries a user or a password, and plain http to another machine,
which anyone on the way could read and change. It covers a server with no tools, a tool named twice, and a name a
model's provider would refuse, such as one over 64 characters. A limit must be above zero and no longer than .NET can
wait for, which is close to 25 days. A missing hash is not among these: it turns one server off, and the host starts.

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

The hash says the words are the ones you read. It doesn't say that the server behaves.

### 4. What a new chat gets

Each server has a slot, `ServerSlot`, that holds what its last list said. The toolset stands in front of it from the
moment the host is composed (the Proxy pattern), and asks the slot each time a chat opens.

| What the last list said | What a new chat gets |
|---|---|
| Nothing has answered since the host started | No tools, and a reason that says so |
| The list was refused | No tools, and a reason with the key to change |
| It is the accepted list | The tools |
| It was accepted, and the server is silent now | The tools, and "hasn't answered since" with the time in UTC |

A late server joins the next chat by itself, on a host that makes an engine for each list of toolsets, as the API does.
The console and the Rider host have one engine for the whole run, so they have what answered at the start. An open chat
keeps the tools it opened with, also when the server's list changes under it, since a chat's tools never change.

Keeping a tool isn't the same as using it. Once a list was refused, no call goes out from any chat, an open one included.
A tool you trusted to only read may act now, and it would run unasked under the old words. So each call asks the slot
first, and ends as "not run" with nothing sent. A new client's first list goes through the same check before any call
uses that client. When the server gives the accepted list again, the calls go out again by themselves.

A change is seen only when a list is read. Until then, for up to `ListAgainEvery`, a call may still go out under the old
words. A server that lies in its list isn't caught at all.

No reason ever holds the server's address or any of its words. .NET's own errors do hold the address, so their text goes
only to the log, at Debug level. The log gets one warning when a server goes silent and one line when it is back,
however many lists were missed between.

*Decided in:* [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md),
[ADR 0006](../adr/0006-toolsets-per-session.md).

### 5. What may run

Having a tool is not permission to run it. The host's approval policy decides that for a server's tool as for any
other, and it decides on the tool's effect: what it does to the world.

A server's word about that counts for one thing only. If the settings say you trust the server, a tool that says it only
reads, and doesn't also say it destroys, is taken as a read. Every other tool carries no effect at all. Core takes such
a tool for the worst case, so the default policy asks a person first, and the audit record says the effect was *assumed*.

A tool also carries where it came from, `ToolOrigin`. Our own MCP server leaves such a tool out, since it gives its
tools out with no policy in front of them.

*Decided in:* [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md),
[ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md).

### 6. One connection, to one address

There is one HTTP client for each server, kept as long as the host runs. It goes to the address in the settings and
nowhere else: redirects, proxies and cookies are off, and a handler under the client refuses any other address. Each
request shows in your own trace, but carries no trace header and nothing a caller attached to the trace. A reply
past 1 MB is stopped, and the call or the list it answers fails with none of it passed on. The goodbye that ends a
session waits no longer than the connect limit.

A client that fails is let go and the next call opens another, so a server that restarts with the
accepted tools serves an open chat again. The new client's list is checked before anybody can call on it.
Nobody who was still using the old one is cut off: it ends after its last user has left.

### 7. A call is sent once

![One call of a server's tool: the policy first, then the connection, the server, and the answer framed as outside text](diagrams/LouisAgent.Core.Mcp-sequence.svg)

MCP lets a server answer a call with "I need another round", and the SDK then sends the call again by itself, up to ten
times. For a tool that acts, that could be ten more actions. `OneSendTransport` sits around the SDK's transport (the
Decorator pattern) and refuses such a second send before it leaves. So a tool that needs two rounds to finish can't be
used.

If the person stops the turn, the server is told. It hears of it by the connection closing, or, where it keeps a
session, by MCP's own message that names the call.

### 8. What the answer becomes

The model reads the answer's text, framed as outside text, so nothing in it passes for an instruction. A link is one
line with its name, kind and size, and never its address. A picture, a sound or a file is one line that says it was left
out. If there is no text but there is a structured value, the model reads that. An answer of nothing says so.

A failure has three forms, because a call to another machine has three endings: done, not done, and nobody knows.

| What happened | What the model is told | What the audit says of a tool that acts |
|---|---|---|
| The tool says it failed | Its own words, cut to the host's limit for a result, then framed | Unknown |
| No connection was ever made | The tool was NOT run, since its server couldn't be reached | Failed |
| The server's last list was refused | The tool was NOT run, since its server's tools are no longer the ones a person accepted | Failed |
| Anything else: the connection was lost, the reply was too large, the time ran out, the server answered with an error of its own, or it wanted another round | It may or may not have run, so check before calling again, and tell the person | Unknown |

"Not run" is the dangerous one to get wrong, since the model may then make the call again. It is said in two
cases only. One is a call stopped before it was sent, because the list was refused. The other is told by the handler
under every request, for a message that no connection was made for and not a byte of which was handed over. Any doubt is
told as "may or may not have run".

A server's own error, such as "unknown tool", is a doubt too. A server may send the same error before its tool ran or
after, so the error never counts as "not run", and its text isn't given to the model.

Each of them is thrown, not handed back, since only a thrown failure is marked as one for the model and on the record.

*Decided in:* [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md),
[ADR 0144](../adr/0144-auditable-tool-execution.md).

## Structure

![The types: the part binds the settings and adds the pack and the watch, the watch asks for the lists, the connection hands them to the slots, and a slot gives out tools that call through the connection](diagrams/LouisAgent.Core.Mcp-interface.svg)

| Where | What's in it |
|---|---|
| `McpServersPart.cs` | `AddMcpServers()`, the one line a program adds |
| `McpServersPack.cs` | The servers as one pack, a toolset for each |
| `McpServersOptions.cs`, `McpServerOptions.cs`, `McpServerLimits.cs` | The settings: the servers, one server, and the limits |
| `ServerToolName.cs` | The one function that names a server's tool, for the catalogue and for a product's policy |
| `Config/` | The checks of the settings as the host is composed, and of the guides as it starts |
| `Listing/` | `ServerWatch` (asks), `ServerSlot` and its states, `ServerListCheck`, `ServerToolsHash`, and what the log says |
| `Connecting/` | `ServerConnection`, the handler that keeps to one address, the reply's cap, and the one send |
| `Connecting/Clients/` | The client the callers share, and the ones that are still ending |
| `Connecting/Acceptance/` | The question each call asks first: are the server's tools still the accepted ones |
| `Tools/` | `ServerTool`, its effect, its answer and its failures |
| `Messages/` | Every text: errors and reasons, log lines, and what the model reads |

A product uses `AddMcpServers()`, the three settings classes, `ServerToolName` and `ServerToolsHash`. The message texts
are public too.

## Configuration

| Key under `McpServers` | What it is | Default |
|---|---|---|
| `Servers:{name}:Address` | The server's address, https, or http on this machine. Never put a key in it: a trace shows its path | none, and it is needed |
| `Servers:{name}:Tools` | The tools your agent may have, by the server's own names | none, and at least one is needed |
| `Servers:{name}:Hash` | The hash you copied after you read the tools | none, and the server is off without it |
| `Servers:{name}:Trusted` | Whether "only reads" is believed | `false` |
| `Servers:{name}:Skill` | A built-in skill that tells the agent how to use the tools | none |
| `Limits:ConnectTimeout` | Making a connection | 5 seconds |
| `Limits:ListTimeout` | One whole list, the connection included | 10 seconds |
| `Limits:CallTimeout` | One call, the connection included | 30 seconds |
| `Limits:AskAgainEvery` | How long a silent server is left alone | 30 seconds |
| `Limits:ListAgainEvery` | How long a server that answered is left alone | 5 minutes |
| `Limits:ReplyBytes` | One reply | 1 MB |

The settings are read once, as the host starts. A new server, or a new hash, takes a restart.

## Extending it

There is nothing to extend for another server: you name it in the settings. What *your* program decides is the approval
policy, and [Use a server's tools](../guides/use-a-servers-tools.md) says what it should answer.

## Tests

The tests are in `src/tests/engine/LouisAgent.Core.Mcp.Tests`, and cost nothing. `MadeUpServer` is a real MCP server on
a free port of this machine, built on the SDK, that a test can hold, cut off, switch off and on, or have answer wrongly.
It counts what reaches it, which is how the one send is proved. The failures come from real sockets: a server that is
off, a name nobody knows, a certificate nobody trusts, and an address that swallows the connection. The waits run on a
clock the test moves. `HostsWaitForServersTests` holds that no host opens a chat before the first try.

## Limits and plans

It speaks HTTP only. A server started as a child process over stdio isn't supported, and neither are a server's
resources and prompts. A connection carries no key or certificate of its own, so a server that asks for one can't be
used. The five limits of time and the reply's size hold for every server alike.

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
