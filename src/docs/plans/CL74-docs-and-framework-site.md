# CL74 Every doc and the framework's site, true again

> **Plan.** A cleanup that checks every framework page and every doc against the code and against today's facts,
> and fixes what drifted. Built unattended on Louis's word, a pull request merged on green.

![Every doc and every framework page, true again: the comparison first, then the pages, then every doc](diagrams/CL74-docs-and-framework-site-overview.svg)

## Context

Louis, 2026-11-29: "after F7 we need to make sure all docs are up to date and that the framework site is up to
date." When F7 closed he picked this next: "1 do it unattended and merge". His example of drift: the comparison page
says Microsoft Agent Framework's "Where it runs" is "Quickstarts on Microsoft Foundry, Foundry hosted agents", and
"Agent Framework do not need foundry anymore. as far as i know."

What was looked up, 2026-11-29. Agent Framework's own hosting page on Microsoft Learn says you "first choose who
operates its infrastructure": Foundry Hosted Agents, or self-hosting in "your web service, container, runtime, or
existing infrastructure" ([hosting](https://learn.microsoft.com/en-us/agent-framework/hosting/)). So Foundry is one
choice, and the cell is out of date. Agent Framework reached 1.0 on 2026-04-03 for .NET and Python
([announcement](https://devblogs.microsoft.com/agent-framework/microsoft-agent-framework-version-1-0/)). Its
repository, `github.com/microsoft/agent-framework`, answered "not found" to every read that day, through the web and
through GitHub's API, though its own samples still link it, so its README could not be a source; Learn's pages are.
Semantic Kernel's README now opens "Semantic Kernel is now Microsoft Agent Framework!".

The repo holds about 480 docs and pictures. Checking each sentence by hand would be weeks, so the docs are checked in
two ways: what a doc names (a type, a file, a setting, a link) is found in the repo by a read-only search, and every
sentence the search flags is read and fixed against the code. The framework's pages are checked claim by claim
(`/write-the-framework`), since a test holds each record.

## Design

Nothing new is built. The comparison's cells change in `Comparisons.cs`, with the day they were read and their
sources, and the pages' tests keep holding them. A doc whose words disagree with the code is rewritten, keeping every
other fact. A finding that needs code changed goes to Louis on a card, never changed here.

No type is added or changed, so there is no interface, architecture or objects picture, and no namespace map.

## Steps

1. **The comparison, read again.** Agent Framework's and Semantic Kernel's cells against their own pages, read
   2026-11-29, the sources' list with them, the day changed.
2. **Overview and Getting started.** Their records against the code they name.
3. **How it works and Features.** The same.
4. **Cost and evals, and Examples.** The same.
5. **The engine's and the hosts' docs.** Every name and link they hold, found or fixed.
6. **The web's, the evals', the site's and the tools' docs.** The same.
7. **The packs', the demos', the guides and the architecture.** The same.
8. **Close.** The records, the write-up, this plan deleted.

## Verification

The framework pages' tests (`dotnet test src/tests/web/LouisAgent.Web.Framework.Tests`) and core's docs rules after
each step; the full suite before the pull request. The comparison page looked at on `:5085` after step 1.

**Done when** every framework page's record is held against the code, the comparison's cells say what the others'
own pages said on the day named, and every doc's names and links are found in the repo or the sentence is fixed.

## Concepts

Skill 18, testing and shipping: docs as a product held to the code, and claims about others held to their sources
on a day.

## Approved during the build

Nothing yet.

---
[Docs index](../README.md) · [Plans](README.md)
