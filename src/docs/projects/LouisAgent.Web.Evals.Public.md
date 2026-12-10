# LouisAgent.Web.Evals.Public — design

> **Kind:** library (`net11.0`, a Razor class library that runs in the browser, which holds no component yet) ·
> **Path:** `src/web/LouisAgent.Web.Evals.Public/` · **References:** LouisAgent.Web.Evals · **Used by:** no site yet

![What a site needs to show one of its runs in public: the run it publishes, read from its own address, the check that run passes first, and the public addresses of its conversations](diagrams/LouisAgent.Web.Evals.Public.svg)

## Purpose

This project lets a site show one real run of its own agent to any visitor, read-only. The live sites run no
evals, so a run can't be fetched from them the way the admin's pages fetch one. Instead a person picks a run, copies
it into the site's own files as `evals/{eval}.json`, writes a short note beside it, and publishes it with the site.
This project reads that file back, checks it holds nothing a stranger shouldn't read, and gives the public pages the
addresses their links use.

It sits apart from [LouisAgent.Web.Evals](LouisAgent.Web.Evals.md), the admin's eval pages, so a site can show a
public run without the admin's pages ever reaching its router. It references that project for the parts both
share: a run's records, the seam a run's links are built through, and the parts a run is drawn with.

The doc follows a run from the site's files to a page: how a site takes the project, how the run and its note are
read, how the check reads every field, and where a conversation's link goes.

## How it works

### 1. A site takes it with one word

A site names `.PublicEvals("guide")` among its areas, with the name of the eval whose run it publishes, and
`PublicEvalsArea` does the rest. It hands the site's router this library's own assembly, `PublicEvalsLibrary`, and
never the admin's, so a site that names only the public evals has none of the admin's pages. It registers the
reader of the published run for that eval, on the site's own `HttpClient`, and the public addresses. The area has
no link or card in the admin, so it needs no admin frame: a site with no admin can name it. A site that names both
`.Evals()` and `.PublicEvals(eval)` has each library's pages once.

### 2. The run and its note are read from the site's own address

`PublishedRun` reads two files under the site's `evals` folder: the run, `evals/{eval}.json`, and the note beside
it, `evals/{eval}.note.json`. The note is a `PublishedRunNote`, the commit the run was made on and, in a line, why
this run was picked. Both are read with `RunJson.Options`, the options a run is written with, so the reader is as
strict as every reader of a run: a field it doesn't know, a field written twice, or a missing one is refused with
a `JsonException`, never half-read.

A site that publishes no run answers `404` for the file, and the reader answers none, so a page can say so in its
own words. Any other failure, such as a site that can't be reached, throws, since a page must not say "no run" when
it only failed to ask. A client with no base address, the one a host registers for the pages it renders on the
server, has nowhere to ask, so it asks nothing and answers none.

![The published run read: a page asks the reader for the run and its note, each one file under the site's evals folder, and a file the site doesn't have is none](diagrams/LouisAgent.Web.Evals.Public-sequence.svg)

### 3. The check reads every field

A published file can be downloaded whole, not only what a page draws, so `PublishedRunCheck.FindProblems` reads
every field of the run before it is published. It writes the run as its JSON with the run's own options, the shape
the file has, and walks every value. Each string is asked four questions. A flip's note is a problem whatever it
says, since it is a person's internal words; the flip itself is fine and says only that the judge was overruled. A
key is a problem: `sk-ant-` or `ghp_` followed by a secret of at least sixteen key characters (`ShortestKey`), a
bearer token as long, or `ApiKey` given such a value after a colon or an equals sign. An e-mail address is a problem
unless it is at `example.com` or a name under it. A path to a user's own folder is a problem: `C:\Users\` either way
of slashing, also as a tool's JSON escapes it, or `/home/` followed by a name, though not inside a web address,
where `/home/` follows a host's or a folder's name.

Each problem is a `PublishProblem`: its kind, a `PublishProblemKind`, and where it is, the path of its field in the
run's JSON, such as `conversations[0].repeats[0].turns[0].transcript.calls[1].result`. Every problem is handed back
at once, never only the first, so a person fixes a file in one round. Reading the JSON rather than the records means
a field added to the run later is read too. The check uses plain string readers, not regular expressions
([ADR 0057](../adr/0057-regex-is-the-last-option.md)). What code can't judge, a person reads before the file is
copied.

![The check, step by step: every string of the run is asked four questions, and each yes is a problem kept with the path of its field](diagrams/LouisAgent.Web.Evals.Public-check.svg)

### 4. A conversation's link stays public

The admin's run parts build a conversation's link through a small seam, `IRunAddresses`, which each page hands
down. `PublicRunAddresses` is the public side of it: a conversation is at `/evals/run/{conversation}`, and a repeat
one level deeper, `/evals/run/{conversation}/{repeat}`, each name escaped so it can't change the address's shape.
The site publishes one run, so no address names a run or an eval.

![Its classes: the area registers the reader and the public addresses, which answer the admin's seam; the check hands back a problem for each thing it finds](diagrams/LouisAgent.Web.Evals.Public-classes.svg)

*Decided in:* [ADR 0134](../adr/0134-an-eval-is-one-file-of-conversations.md), on a public run;
[ADR 0120](../adr/0120-nothing-is-hand-wired-from-the-framework.md), on an area a site names;
[ADR 0049](../adr/0049-nothing-is-compatible-before-a-sale.md), on a strict reader.

## Structure

The place to look things up.

```
src/web/LouisAgent.Web.Evals.Public/
├── PublicEvalsArea.cs     # .PublicEvals(eval): the router's pages, the reader, the addresses
├── PublicEvalsLibrary.cs  # the assembly the router is handed
├── Runs/                  # PublishedRun, PublishedRunNote, PublicRunAddresses: the run read, and its links
└── Checks/                # PublishedRunCheck, PublishProblem, PublishProblemKind: what keeps a run back
src/tests/web/LouisAgent.Web.Evals.Public.Tests/   # the area, the reader, the addresses, the check
```

## Configuration

None of its own. It reads with the site's own `HttpClient`, and the eval's name comes from the site's areas.

## Tests

`LouisAgent.Web.Evals.Public.Tests` holds the area (`PublicEvalsAreaTests`): what it registers, that it needs no
admin, that it brings none of the admin's pages and `.Evals()` none of its own, and that a site naming both has
each library's pages once. It holds the reader over a stub of the site (`PublishedRunTests`): a run and its note
read whole, a missing file as none, a file that isn't a run refused, a site that can't be reached, and a client
with no address. It holds the addresses (`PublicRunAddressesTests`), and the check (`PublishedRunCheckTests`), which
puts each kind of finding in every string field of a run and finds it there, finds a flip's note, hands back every
problem at once, and finds nothing in a clean run that comes close to each.

## Limits and plans

It has no page yet, and no site names it. It is not a package
([ADR 0130](../adr/0130-the-framework-is-published-as-packages-one-tag-each.md)).

## Related docs

[LouisAgent.Web.Evals](LouisAgent.Web.Evals.md) · [LouisAgent.Evals.Contracts](LouisAgent.Evals.Contracts.md) ·
[Run an eval](../guides/run-an-eval.md) · [Test projects](tests.md)

---
[Docs index](../README.md) · Related: [Projects](README.md) · [Plans](../plans/README.md)
