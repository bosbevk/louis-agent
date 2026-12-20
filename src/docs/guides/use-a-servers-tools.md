# Use a server's tools

> **How-to.** Give your agent the tools of another program that speaks MCP over HTTP: name it in the settings, read its
> tools, copy one hash, decide what may run, and let it read the links its tools give. **Elsewhere:** how it works
> inside in
> [LouisAgent.Core.Mcp](../projects/LouisAgent.Core.Mcp.md); handing *our* tools to an outside client in
> [Change the MCP server](change-the-mcp-server.md); why a server is held to a hash in
> [ADR 0028](../adr/0028-packs-stay-convertible-to-mcp.md).

![Use a server's tools at a glance: one line in the program, the server in the settings, the hash you copy once, and the policy that says what runs](diagrams/use-a-servers-tools.svg)

Use this when the tool you want already runs somewhere else, such as a camera's own program or a company's system. The
[Model Context Protocol](https://modelcontextprotocol.io) (MCP) is how it offers its tools, and this guide calls such a
program a *server*. A server needs an address that speaks Streamable HTTP and asks for no key.

![Using a server's tools, step by step: add the line, name the server, start and read the log, copy the hash, start again, and name the toolset in the voice](diagrams/use-a-servers-tools-flow.svg)

## 1. Add the line to your program

Reference the package `LouisAgent.Core.Mcp`, and add one line where your program composes its host:

```csharp
using LouisAgent.Core.Mcp;

builder.AddLouisAgent(agent => agent
    // your provider, packs and identities
    .AddMcpServers());
```

## 2. Name the server in the settings

Give the server a name, its address and the tools your agent may have, in the program's `appsettings.json`:

```json
"McpServers": {
  "Servers": {
    "gate": {
      "Address": "http://127.0.0.1:5100/mcp",
      "Trusted": true,
      "Tools": [ "look", "turn" ]
    }
  }
}
```

The name is the first part of every tool's name, so the model sees `gate_look` and `gate_turn`. Use lowercase letters,
digits and dashes. Name it for the place or the job, not for the kind of thing: a server called `camera` with a tool
`camera_pan` gives `camera_camera_pan`.

The address is https, or plain http when the server runs on this machine. Never put a key in it, not in its path and not
after a `?`, since a trace shows the path. A server that asks for a key isn't supported yet.

Set `Trusted` to `true` only for a server you run yourself or believe. It lets a tool that says it only reads run
without asking you.

Keep `Tools` in one settings file. .NET joins a list in two files item by item, so a list in
`appsettings.Development.json` lands on top of the first one's items.

## 3. Start the host and read the tools

Start the host. The server is off, because you haven't said that you read its tools, and the log says what to do:

```text
McpServers:Servers:gate:Hash isn't set. Read in the log what the server gate says of its tools, then set the key to
9f2c… and start the host again
```

Below that line is everything the server says of each tool you named: its titles, its description, what it takes and
gives, and its hints. Read it as if a stranger wrote it, since the model will read every word. Look for text that gives
the agent orders, and for characters shown as numbers, such as `[U+200B]`, which are ones you wouldn't have seen. A
description is logged on one line, so a change in its spaces or line ends alone gives a new hash and the same words in
the log.

## 4. Copy the hash

Happy with it? Copy the hash into the settings and start the host again:

```json
"Hash": "9f2c…"
```

That is your signature under those words. If the server changes any of them later, it goes off: new chats don't
get its tools, and an open chat keeps them but its calls aren't sent. The log shows the new words and the new hash. A
tool you didn't name may come and go without a word.

One changed word in an update is enough, so plan for it. Update the device, read the log, set the new hash and start the
host again, all in one go. The change is noticed at the next list, within five minutes by default.

## 5. Name the toolset in the agent's voice

The server is now a toolset with the server's name. Name it in the `toolsets:` line of the voice file, with a `?`:

```yaml
  toolsets: gate?
```

The `?` lets a chat open without the server when it is off. Without it, a chat that needs the server is refused with
the reason. Don't name a server through the identity's `Packs`, since that makes every server a required one. A name
that isn't in the settings at all is refused, even with a `?`.

Never name a server in the voice of an agent that visitors talk to. A trusted read runs in a visitor's chat too.

The agent isn't told about a server that was skipped. Say in its voice which ones it should have, so it can tell its
person that one is missing. Your program sees them all at `GET /v1/toolsets`, each with its reason.

If the agent needs to know more than the server's own words tell it, write a guide: a built-in skill at
`skills/{name}/SKILL.md` among your pack's or your identity's prompts. Put its name in the server's `Skill` setting, and
every chat with the toolset reads it. A name that isn't there stops the start, and the message names the file it looked
for.

## 6. Decide what may run

With no policy of your own, a trusted read runs and every other tool waits for a person's yes. That is right for a chat
with someone in it. Work that nobody watches needs a policy that answers run or refuse and never ask, because an ask
ends the turn and waits.

Write one `IApprovalPolicy` and hand it to the host with `.Approvals(…)`. Make the tool's name with the same function
the catalogue uses, so the two can't be spelled differently:

```csharp
public ToolApproval Decide(ToolEffect effect, string tool, TurnIdentity? identity) =>
    tool == ServerToolName.Of("gate", "turn") && identity?.Name == "watchman"
        ? ToolApproval.Run
        : AskBeforeDestructive.Instance.Decide(effect, tool, identity);
```

Take care with a policy that runs whatever it doesn't name. It runs a server's tools too.

## 7. Let the agent read the links (when its tools give them)

Some tools don't hand their result back in the answer. They answer with a *link*, MCP's `resource_link`, which says
"it's here, ask me for it". A camera that keeps its picture and answers with a link to it works that way. Out of the
box your agent reads such a link as one line, with its name, kind and size, and can't follow it. Skip this step if
the server's tools only answer with text.

To let the agent follow a server's links, set `ReadsLinks` on that server:

```json
"gate": {
  "Address": "http://127.0.0.1:5100/mcp",
  "Trusted": true,
  "Tools": [ "capture" ],
  "ReadsLinks": true
}
```

The toolset gains one tool, `gate_read_link`, so don't name a tool of your own server `read_link`: the host refuses to
start, and names the key. Each link in the server's answers now reaches the model as a *handle*, a short name such as
`gate-1`, with the link's name, kind and size and the name of the tool that reads it. The model never reads the
link's address. It hands the handle to `gate_read_link` in the same chat, and the read goes to that server and no
other. A text comes back framed, as every answer from a server does. A JPEG, PNG, GIF, WebP or PDF is kept as one of
the chat's files under the handle's name, and the model reads only that name. Any other kind, a sound among them, is
refused. With `ReadsLinks` on, a picture or a PDF sent inside an answer, rather than linked, is kept the same way.

Then do these, in order:

1. Raise `McpServers:Limits:ReplyBytes` for a server that sends pictures. One reply may hold 1 MB by default, and a
   picture travels inside it as base64, a third larger than its bytes. So the default lets through a picture of a
   little under 768 KB. Set it from the size of the largest picture the server keeps.
2. Give the agent a tool that looks at a picture, since the model running the chat never sees one. A pack's tool
   takes it by its file name, as [Build a pack](build-a-pack.md#when-a-tool-needs-a-model-or-reads-a-photo-or-a-pdf)
   shows, and when it has read the picture it calls `Forget` with that name. A chat's files have a limit in all, 20 MB
   on the API by default, and once they're full the next picture isn't kept.
3. Name `gate_read_link` in your server's guide, the skill its `Skill` setting names, if it has one. List it under
   `metadata.loaded` in the guide's header beside your everyday tools, as `loaded: gate_capture, gate_read_link`, so
   the read tool stays in the model's sight when tool search keeps the rest out of it.
4. Name your picture tool in the agent's voice, so the model knows which tool takes the file's name the read tool
   gives it.

Only the API keeps a chat's files. On the console or in Rider, the read tool still reads a text, and says a picture
can't be kept here. A handle reads in the chat that got it, for 15 minutes and while it is among that server's
newest 64 links in the chat; `Limits:LinksLastFor` and `Limits:LinksKept` change those. A chat the API brings back
from its store starts with no links, so the agent calls the tool again for a new handle.

## When a server is off or goes silent

| What you see | What it means | What to do |
|---|---|---|
| "hasn't answered since this host started" | The server is off, or its address is wrong | Start it. It is asked again every 30 seconds, and joins the next chat on an API host |
| "hasn't answered since" and a time | It worked and went silent. Its tools stay, and a call to it says it couldn't be reached | Start it. Nothing else |
| "isn't set", or "aren't the ones … was set for" | No hash, or the server's words changed | Read the log again, copy the new hash, start the host again |
| "which the server … doesn't list" | A tool you named isn't there, or the server declares its headers wrongly, and MCP has a client leave such a tool out | Fix the name in `Tools`, or update the server |

A host with one engine for its whole run, the console or Rider's, has the servers that answered at its start. One that
comes later joins at the next start.

## When a call fails

The agent is told one of three things. The tool says it failed, in its own words. Or the tool was **not run**, because
the server was never reached, or because its tools are no longer the ones you accepted. Or it **may or may not have
run**, and then the agent is told to check before it calls again and to tell the person. For a tool that acts on the
world, say in the agent's voice how it can check.

A call made in the minutes before a change is noticed still goes out. If the server has taken the tool away by then, it
usually ends as "may or may not have run", since the server's own error doesn't prove that nothing happened. The log has
the reason at Debug.

## When a read fails

A read asks the server to change nothing, so its endings are told a little differently from a call's.

| What the agent is told | What it means | What it should do |
|---|---|---|
| The read tool was NOT run, since no link with that handle can be read in this chat now | The handle is past its 15 minutes, was pushed out by newer links, or isn't this chat's. Nothing was sent | Call the tool that gave the link again, for a new handle |
| It read nothing, since the server no longer has what the link pointed to | The server answered "not found" | The same: call the tool again |
| It was NOT run, since the server couldn't be reached, or its tools are no longer the ones you accepted | As for a call | Tell the person |
| It gave no result, and why: too large, too slow, cut short, or the server asked for another round | The read failed on the way | It may try once more, then tell the person |
| It wasn't kept, and why: this host keeps no files, the picture is past the size one file may be, or the chat's files are full | The read worked, but the chat wouldn't keep the picture | Tell the person; on a full chat, a tool should forget the pictures it has read |
| Its bytes aren't the kind the server called them, or the kind isn't one that's read | Nothing was kept | Tell the person |

## Check it

- [ ] `GET /v1/toolsets` shows the server as available, with no reason beside it.
- [ ] The tools have the names you expect, and a read runs.
- [ ] A tool that acts is asked about, run or refused as your policy says.
- [ ] With the server switched off, a chat still opens, and the log has one warning and no address.
- [ ] `McpServers:Limits:CallTimeout` is shorter than your own limit for a turn, or yours ends the call first.
- [ ] A health check allows for the start: a dark server holds it for up to `ListTimeout`, 10 seconds by default.
- [ ] On Claude, a chat with more than ten tools that could wait keeps them out of sight until the model searches. If
  it doesn't find your server's, set `Agent:ToolSearch` to `off`.
- [ ] No hosted service of a console program takes `AgentHostContext` in its constructor. .NET makes every hosted
  service before the servers are asked, and the context would then build the one engine without them.
- [ ] With `ReadsLinks` on, a link's line shows a handle and no address, and the read tool reads it in the same chat.
- [ ] A picture the server keeps fits under `Limits:ReplyBytes`, with a third added for base64.
- [ ] Your picture tool finds the file by the handle's name and forgets it once it has read it.

---
[Guides](README.md) · [Docs index](../README.md) · Related: [LouisAgent.Core.Mcp](../projects/LouisAgent.Core.Mcp.md) · [Build an identity](build-an-identity.md)
