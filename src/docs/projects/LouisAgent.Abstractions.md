# LouisAgent.Abstractions — design

> **Explanation.** What every pack, identity and the engine agree on: the contracts they share, and the small parts
> they all use. **Elsewhere:** how a pack is built on it in [Build a pack](../guides/build-a-pack.md); the web's
> messages, choices and page readers in [LouisAgent.Core.Web.Abstractions](LouisAgent.Core.Web.Abstractions.md);
> the rule that core ships no agent in [ADR 0076](../adr/0076-core-ships-no-agent.md).

> **Kind:** contracts library (`net11.0`) · **Path:** `src/engine/LouisAgent.Abstractions/` · **References:**
> `LouisAgent.Choices`, and the embedded file provider package · **Used by:** `LouisAgent.Core`,
> `LouisAgent.Core.Web.Abstractions`, `LouisAgent.Web`, `LouisAgent.Accounts`, every pack and every identity, and
> two of the docs' tools

![The contracts everything agrees on: the pack contract, the web it names, the shared texts and rules, and the small parts](diagrams/LouisAgent.Abstractions.svg)

## Purpose

A pack is what an agent can do, and an identity is who the agent is. Neither may reference the engine, and the
engine never references either of them ([ADR 0027](../adr/0027-engine-identities-and-packs.md)). They still have to
agree on something: what a pack is, what the engine hands it when it builds its tools, and how a tool's text is
written. That agreement is this project.

It references nothing of ours but `LouisAgent.Choices`, the small project that reads an enum's names. So someone who
writes a tool takes this one package, and no engine, no provider and no host comes along. It names no pack and no
identity, so it stays the same whichever ones a program loads.

The doc tells the contract first, then what the engine hands a pack, then the shared parts every side uses, and
ends with where the web's own parts went and why.

## How it works

### 1. A pack and an identity

A pack implements `IAgentPack`. It gives its name, its toolsets, its prompts as embedded files, and the settings it
requires. It may also give read-only data feeds, imports and screens, and each of those defaults to none. A toolset
is a `PackToolset`: its name, what it's for, the skill it always loads, which settings are still missing, and a
function that builds its tools. One whose tools live in another program also names those tools itself, and may give a
reason why it is off just now.

An identity implements `IAgentIdentity`. It gives its name, its prompts and the packs it uses, by their names. The
rest has a default: its default voice, whether it is a demonstration, the agents it may call, its sequences, and
how each answer ends. Neither interface references the other's project, only a name, so a program's catalogue joins
them when it starts.

![The pack contract: an identity names its packs, a pack holds its toolsets, and a toolset builds its tools from what the engine hands it](diagrams/LouisAgent.Abstractions-interface.svg)

### 2. What the engine hands a pack

When the engine builds a pack's tools, it hands each toolset an `IPackContext`. That holds the workspace's root,
the browser if there is one, the search provider, the page renderer, a new fetcher for each call, the currency
rates, the script interpreters, the site's places and the chat's files. A toolset reads only what it needs, and
says which settings it misses from the same context.

Because the context names the web's four interfaces, `IWebBrowser`, `IWebSearchProvider`, `IPageRenderer` and
`IPageFetcher`, they live here, with the records they carry: a search's query and its results, a rendered page, a
browser's visit and its cookies. An interface stays with the contract that names it. This is Fowler's Separated
Interface: the contract and its interfaces sit in one package, and the code that implements them sits in another,
`LouisAgent.Core.Web`, which a pack never sees.

### 3. The shared texts

Every text a tool answers with, and every log line, is a member of a message enum, with the words in its
`[Description]` and named holes filled from a record ([ADR 0009](../adr/0009-message-text-as-enum-templates.md)).
`MessageText` fills them, and `MessageLogging` writes one to a log. `ToolMessage` holds the texts two areas share,
here so a pack and the engine say them the same way. `LogContent` decides what a log line shows of a value it was
given: by default a hash and a length, never the value itself. For a tool call it shows the names the tool declares,
and folds the names it doesn't into one count and one hash, since a name the model makes up can be anything, an
email address too. The line stops at 2,000 characters, and no value the model sends, however odd, can make it throw
and stop the call.

### 4. The shared rules

Some rules must hold the same wherever they are asked, so they live here, once. `WorkspaceBoundary` keeps a path
inside the workspace: relative only, never above the root, never through a symbolic link. `SensitiveFiles` names the
secret files no tool reads, and `SecretDiffs` takes their content out of a patch of several files, so a diff lists
a secret file and shows none of it.

`SecretDiffs` cuts a patch where each file's part starts, and `PatchHeader`, in `Workspace/Patches/`, reads what git
wrote above that file's changes, by the format git documents
([diff formats](https://git-scm.com/docs/diff-format)). That may be a file compared with one other (`diff --git`), or a
merge's or a conflict's (`diff --cc`, `diff --combined`). A name with unusual characters comes in quotes, which
`QuotedPath` takes off, and a colour a setting of git's adds is read past (`PatchLine`). A file is judged by every name
its header gives. Only the first line of a hidden part stays, so you still see that the file changed. When the header
names no file for certain, the part is hidden too, and the words that stand for a hidden part cover both. A part that is
no secret's, and text that is no patch at all, such as an error of git's, comes back exactly as it was. Whoever shows a
patch filters it before anything else is done to it.

`ProcessRunner` is the one way to start a process: arguments passed as data, no shell, output captured and bounded
([ADR 0004](../adr/0004-arguments-as-data.md)). A run ends at its time limit or when its
caller's token is cancelled, and the programs it started end with it. .NET finds those programs by their parent, which
misses one whose parent has already ended, and on Windows what Git Bash starts. So `ProcessTree`, in `Tools/Processes/`,
also gives each run a group that holds whatever it starts: a job on Windows, a session elsewhere (`ProcessSession`). A
stop ends the whole group, then waits at most five seconds for the last output. A run that ends by itself leaves alone a
program it detached, such as a build server. But when a script ends and a program it left still holds its output, the
run isn't over: at the limit it is stopped, and reported as killed. Outside Windows a program can leave the group by
opening a session of its own. When something still holds the output after a stop at the limit, or the system refuses to
end it, the answer says it may still be running, never that it was killed. A cancelled call has no answer to say it in, so
the host's log says it as well, with the program's name and its process id and never its arguments.

`ProcessRunner.RunApartAsync` is the same run for a caller that needs a program's two outputs apart and exactly as
written, as the API's git and the git pack do for a diff. When such a program can't be stopped, the answer quotes the
end of its error output. `CreateStartInfo` builds the start alone, as an account's user with the host's settings taken
out. The file, script and dotnet packs use them, and so do the API's workspace and git
endpoints.

Git has two parts of its own here, in `Tools/Git/`, which the git pack, the API and our orchestrator all ask.
`GitReads` holds what keeps a git read to a read. Its `DiffOptions` also have git write a diff's headers as it documents
them, without colour and with `a/` and `b/` before the names, whatever the repository's settings say. `CommitOf` turns
a reference into the commit it stands for, so a read of a commit shows a commit and nothing else.

`GitSettings` is what a repository's configuration has git do by itself. Git lists it before every command, and two
things are done with the list. A read gets every program it names passed empty, so none runs. And some settings name a
file git reads for itself. When one of them names a secret file, or a link that leads to one, git isn't run at all, and
the answer says which setting it is. A `mailmap.blob` given by a bare hash or a tag is refused too, since nothing there
says which file it is. Git reads two files without any setting, `.git-blame-ignore-revs` at the repository's top and
`.git/info/attributes`, and a link there is held to the same rule.

A tool that ends the turn, such as the site's `Offer`, carries the person's answer in its `answer`, and a model
sometimes writes that answer as text beside the call too, often in other words. `AnswerBeside`, in `Tools/Answers/`,
says what the person reads of the two. It counts each one's distinct words, and when at least six in ten
(`SaidTwiceShare`) of the shorter one's words are in the other, the two are one answer said twice: the one with more
words is kept, the call's on a tie. Otherwise both are kept, the text first, as when the text is the whole answer
and the call carries only a closing line. Which text counts as beside the call is its rule too: the text after the
turn's last call that did other work (`FindLastWork`, over each part's `AnswerPart`). A refused call showed the
person nothing, so it ends no such work, and text written before a refused call and its retry is still beside the
call that went through. The chat's drawing and the evals' transcript both ask it, so the person
and the judge read the same answer.

A tool that changes something can also say, when it fails, that it changed nothing. The engine's audit records each
call that isn't read-only as unknown when it throws, since a tool that failed halfway may have done part of its
work. A tool that stopped before anything that could change the world throws `EffectNotAppliedException`, in
`Tools/Outcomes/`, and its call is recorded as failed instead. It is thrown only from such a point, since the record
then says nothing was done. Its message is what the model reads, as with any failure.

The other way round, a tool may answer with text though its effect was cut off, as a script killed at its time limit
does. The code that cut it off calls `EffectOutcome.ReportUnknown()`, beside that exception, and the call is recorded
as unknown. The report goes to whoever watches the call, the engine's audit, and not to the model, so no tool's text or
signature says it. With nobody watching, as in a program of someone else's, it does nothing. A look-up on the way to the
work, such as a script runner asking an interpreter its version, listens for itself with `EffectOutcome.Watch()`, so one
cut off says nothing of the call. The Python look-up also switches off the Windows install manager's automatic install,
since asking for a version must never install one.

One more shared rule is about what the model reads rather than what a tool may touch. A page, a search's results,
another agent's answer or a tool's result is text from outside, and `OutsideText` frames it: an opening line that
names where it came from, the text, and a closing line, both lines carrying the same boundary. The source is an
`OutsideSource`, a kind of ours (`OutsideSourceKind`: a web page, search results, an agent's answer, a sequence's
step or a tool's result) and a name our code chose, such as a tool's name or an agent's address. A name holds only
ASCII letters, digits and `- _ . :`, at most 64 characters, and anything else is refused, so the opening line holds
nothing a page wrote. The boundary is the first 128 bits of a SHA-256 over a fixed tag, the source and the text,
each after its length, written as 32 hex characters. It is made from the text rather than drawn at random, so the
same text frames to the same bytes on every machine and a recorded answer replays exactly. A text that writes a
closing line of its own would have to guess its own boundary, a search of about 2^118 tries, and every `<outside-text`
and `</outside-text` inside it, in any case and spacing, has its `<` turned into a `‹` by one fixed rule, so nothing
inside can open or close a frame. The frame lowers the odds that outside text is taken for an order; it is not where
anything is allowed or refused, which stays with the approvals
([ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md)).

The frame is for the model, so where a person is shown the same text, the frame comes off again.
`OutsideText.TryReadInside` takes a framed text and gives back what is inside: it holds only when the first line is an
opening line, the last is a closing line, and both carry the same 32-character boundary. It doesn't work the boundary
out again, since the frame holds the text with its tag shapes made harmless while the boundary was made from the text
as it came, and that same change already means nothing inside can end the frame early. A `‹` it put in stays in what
is shown. Text that isn't a whole frame is not read, and its caller shows it as it is.

### 5. The small parts everyone uses

The rest are small, and each is here because more than one side reads it. `PromptFolder` and `PromptFileName` say
where a prompt sits, the one set of names the engine, the identities and the packs share. `TurnIdentity` says who a
turn runs as, so a tool can tell a demonstration from a real request without the model saying so. `SiteFocuses` is
a site's focus rule, which the site's API and its widget ask alike. `ByteSize` and `Duration` write a size and a time
the way a person reads them, and `SettingBounds` writes the ends of a setting's range as the text a range check
reads, so a limit says what its bound means.

`DraftProblem` is one thing wrong with a draft the model proposed: the words it reads, the field of the draft it is
in, and the values that would do where there is a known set. A check of a typed draft hands back every problem it
finds as a list of them, instead of stopping at the first, so the model fixes them all in one round. It names no
kind of draft, so the engine's check of a skill and a pack's check of its own drafts hand back the same thing.

The products a host serves are here too, in `Tenancy/`, since both the API and the accounts read them and the
accounts reference no engine. `ProductOptions` is one entry of the `Products` setting, and `ProductHosts` answers
which product an address names, and what each product's settings say, after refusing settings that can't be right
([what the API does with it](LouisAgent.Api.md#1-starting-up)). `TenantScope` names whose data a request may reach: a
product, a tenant and a person. `ITenantAccess` is how a host gets one. It is asked with the product, the person and the
tenant they chose, and answers with the scope, or with nothing when that tenant isn't theirs. The API asks it, and the
accounts answer it ([which tenants are a person's own](LouisAgent.Accounts.md#4-the-product-and-the-tenants)), so
neither has to know the other. `IOperatorAccess`, in `Tenancy/Operators/`, is the same kind of question about whoever
runs the host: the API asks it before every route of the operator's, and the accounts answer yes or no
([who the operator is](LouisAgent.Accounts.md#12-the-operator)). A host that registers none has no accounts, and keeps
the admin key. `RouteCallers`, in `Tenancy/Routes/`, is the mark a route carries to say who may call it, here so that
the accounts' routes and the API's carry the same one
([what each lets in](LouisAgent.Api.md#on-a-host-with-accounts-a-route-says-who-may-call-it)).

### 6. Where the web's other parts are

The web has more shared parts than the four interfaces: the texts its tools answer with, the providers a host may
name, the helpers that read a page, the exceptions, and the stand-ins for a part that isn't set up. Only the agent's
web access and the web pack use those, so they are a project of their own,
[LouisAgent.Core.Web.Abstractions](LouisAgent.Core.Web.Abstractions.md). The web contracts are split by who names
them: what the pack contract names stays here, and what only the web's own code names goes there. So a pack that
doesn't read the web takes only this package.

*Decided in:* CL15, F41.3.1, [ADR 0027](../adr/0027-engine-identities-and-packs.md),
[ADR 0076](../adr/0076-core-ships-no-agent.md).

## Structure

The place to look a file up. Paths are from `src/engine/LouisAgent.Abstractions/`.

| Path | What's in it |
|---|---|
| `Packs/` | `IAgentPack`, `IAgentIdentity`, `IPackContext`, `PackToolset`, `IDataFeed`, `EmbeddedPrompts`; `Files/` (a chat's files), `Imports/`, `Screens/`, `Sequences/` (an identity's sequences) and `Settings/` (`IPackOptions`) |
| `Web/` | The four interfaces the pack context names, and the records they carry |
| `Messages/` | `MessageText`, `ToolMessage`, `ScreenMessage`, `TextErrorMessage`, `HolesAttribute`, and their holes; `VisibleText`, a text from outside with a code for each character that doesn't show, as it stands, in quotes or line by line: for the terminal's question and opening, and for `/tools`, which puts a tool's name and words between backticks |
| `Logging/` | `MessageLogging`, `LogContent` and `LogContentMode`, `PackLog` |
| `Guardrails/` | `Workspace/` (`WorkspaceBoundary`, `SensitiveFiles`, `SecretDiffs`, and `Patches/`: `PatchHeader`, `PatchLine` and `QuotedPath`, what git writes above a file's changes, read), `Frames/` (`OutsideText`, `OutsideSource`, `OutsideSourceKind`), and `Messages/` with their holes |
| `Tools/` | `ProcessRunner` and the script runners, `ScriptInterpreters`, `ToolEffectAttribute`, `EndsTurnAttribute` (with `Answer`, the name of the parameter that carries the person's words), `Listing/` (the workspace's walk and tree), `Processes/` (`ProcessTree`, a running program with all it started, waited for or stopped, `ProcessSession`, the group it runs in outside Windows, `OutputRead`, one of its outputs read whole, and `Messages/`, the log's line on one that may still run), `Git/` (`GitReads`, what keeps a git read to a read, and `GitSettings`, what the configuration has git run and read by itself), `Answers/` (`AnswerBeside`, `AnswerKept` and `AnswerPart`, what the person reads of an answer said beside its call) and `Outcomes/` (`EffectNotAppliedException`, what a tool throws when it changed nothing) |
| `Prompts/` | `PromptFolder`, `PromptFileName` |
| `Sessions/` | `TurnIdentity` |
| `Tenancy/` | `ProductOptions`, `ProductAudience`, `ProductHosts` with its `ProductChecks`, `TenantScope`, `ITenantAccess`, `Operators/` with `IOperatorAccess`, `Routes/` with `RouteCallers`, and `Messages/` with their holes |
| `Drafts/` | `DraftProblem` |
| `Sites/` | `SiteFocuses`, `ISitePlaces`, `SitePlace` |
| `Measures/`, `Settings/`, `Pricing/` | `ByteSize`, `Duration`; `SettingBounds`, `SettingText`; `ICurrencyRates` |

## Tests

Its tests are in `src/tests/engine/LouisAgent.Core.Tests/Abstractions/`, a folder for each of its own: the process
runner, the workspace's walk and tree, the measures, the chat's files and the sequences, the prompts' layout, a
turn's identity, the settings' bounds and a site's focuses. The guardrails' tests are beside core's, in
`src/tests/engine/LouisAgent.Core.Tests/Guardrails/`: `Workspace/` for the paths and secret files, `Frames/` for the
frame. `ProjectReferenceTests` holds that a pack and an
identity reference this project and nothing of the engine, and that only the packs its `WebPacks` names reference
the web's contracts beside it.

## Limits and plans

It is a package of its own ([ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md)), with no
release yet: [Publish the framework](../guides/publish-the-framework.md) says it is tagged before the next release of
`LouisAgent.Core`.

## Related docs

[LouisAgent.Core](LouisAgent.Core.md) · [LouisAgent.Core.Web.Abstractions](LouisAgent.Core.Web.Abstractions.md) ·
[Build a pack](../guides/build-a-pack.md) · [Build an identity](../guides/build-an-identity.md)

---
[Projects](README.md) · Related: [LouisAgent.Core](LouisAgent.Core.md) · [LouisAgent.Core.Web.Abstractions](LouisAgent.Core.Web.Abstractions.md)
