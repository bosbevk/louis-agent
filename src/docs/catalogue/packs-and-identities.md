# Packs and identities

> **Reference.** What an agent is built from: the contracts every identity and pack implements, every pack in the
> repository with its tools, and the data a pack can share. Each feature, how far it is built, and where it lives.
> **Elsewhere:** how to write one in [Build a pack](../guides/build-a-pack.md) and
> [Build an identity](../guides/build-an-identity.md); each pack's design in
> [the packs' docs](../../../packs/docs/projects/general-packs.md); the split in
> [ADR 0027](../adr/0027-engine-identities-and-packs.md).

![Packs and identities: an identity says who the agent is, packs say what it can do, and the catalogue joins them on the engine](diagrams/packs-and-identities.svg)

You build your own agent without touching the engine. You write an identity, which says who the agent is, and you
pick or write packs, which say what it can do. A pack references no other pack, no identity and no eval, and an
identity names its packs only by name, so either can be swapped. Only a program's catalogue knows them all, and the
host joins them to the engine when it starts.

The page has three parts: the contracts in `LouisAgent.Abstractions`, the packs this repository ships, and the data
screens, feeds and imports a pack can add. A pack's tools live in `packs/tools/LouisAgent.Packs.{Name}`, its tests in
`packs/tests/`, and its own web views, where it has them, in `packs/web/`.

## The contracts

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| `IAgentIdentity` | Who an agent is: its name, its embedded prompts (voice, modes, skills, subagents, lookup agents), the packs it uses by name, the addresses it may ask, its sequences, and whether it is a demonstration | Built | `src/engine/LouisAgent.Abstractions/Packs/IAgentIdentity.cs` |
| `IAgentPack` | What a pack is: its toolsets, its prompts, its settings, and any screens, feeds and imports | Built | `src/engine/LouisAgent.Abstractions/Packs/IAgentPack.cs` |
| `IPackContext` | What the engine hands a pack when it builds the tools: the workspace, the session's files, the web, a model for its tools, its settings | Built | `src/engine/LouisAgent.Abstractions/Packs/IPackContext.cs` |
| `PackToolset` | A named group of a pack's tools with its own instructions | Built | `src/engine/LouisAgent.Abstractions/Packs/PackToolset.cs` |
| Sequences | `AgentSequence`, `StepInput` and `StepFailure`: an identity's fixed order of agents | Built | `src/engine/LouisAgent.Abstractions/Packs/Sequences/` |
| Session files | `ISessionFiles`: the photos and PDFs a chat was sent, by reference | Built | `src/engine/LouisAgent.Abstractions/Packs/Files/` |
| The web a pack is handed | `IWebBrowser`, `IWebSearchProvider`, `IPageRenderer`, `IPageFetcher`, and their records | Built | `src/engine/LouisAgent.Abstractions/Web/`, `LouisAgent.Core.Web.Abstractions` |
| Shared texts and rules | Message enums with named holes, tool effects, the workspace guard, `ProcessRunner` and the script runners | Built | `src/engine/LouisAgent.Abstractions/Messages/`, `Guardrails/`, `Tools/` |
| Typed drafts | `DraftProblem` and the shape of a draft checked whole ([ADR 0140](../adr/0140-a-typed-draft-is-one-record-checked-whole.md)) | Built | `src/engine/LouisAgent.Abstractions/Drafts/` |
| A pack stands on its own | A test reads every pack's project file and fails one that references another pack or an identity | Built | `src/tests/engine/LouisAgent.Core.Tests/Boundaries/ProjectReferenceTests.cs` |
| Packs stay convertible to MCP | A test holds every pack's tools to shapes MCP can carry, and another that every tool declares its effect | Built | `packs/tests/LouisAgent.Packs.Rules.Tests` |

## The packs

Every pack is optional: an application loads only the packs its identities name. The toolset's name is what a session
asks for when it opens.

| Pack | Toolsets | What it does | Its tools | Status |
|---|---|---|---|---|
| Calculator, `LouisAgent.Packs.Calculator` | `calculator` | Does arithmetic in code, so the model never works a sum out in its head | `Calculate` | Built |
| Docs, `LouisAgent.Packs.Docs` | `docs` | Lists, searches and reads the docs in a configured folder | `ListDocs`, `SearchDocs`, `ReadDoc` | Built |
| Files, `LouisAgent.Packs.Files` | `files` | Works with the workspace's files: lists, finds, searches, reads, writes, appends, copies, renames and deletes, and reads PDF, Word and Excel as text (PdfPig, OpenXml, ExcelDataReader) | `ListWorkspaceFiles`, `ListDirectoryTree`, `FindFiles`, `SearchWorkspace`, `PathExists`, `GetFileInfo`, `ReadWorkspaceFile`, `ReadDocument`, `ReadTable`, `WriteWorkspaceFile`, `AppendToFile`, `CopyFile`, `RenameFileOrDirectory`, `CreateDirectory`, `DeleteFile`, `DeleteDirectory` | Built |
| Git, `LouisAgent.Packs.Git` | `git` | The whole of everyday git, 38 tools: status, diffs, staging, commits, branches, tags, stashes, remotes, history, blame, config, merge, rebase, cherry-pick, fetch, pull, push and reset | `GetStatus`, `HasUncommittedChanges`, `Stage`, `Unstage`, `Commit`, `AmendCommit`, `DiffUnstaged`, `DiffStaged`, `DiscardUnstaged`, `ResetHard`, `Stash`, `ListStashes`, `ApplyStash`, `GetLog`, `ShowCommit`, `GetRepositoryInfo`, `Blame`, `FileHistory`, `SearchCommits`, `GetConfig`, `SetConfig`, `Push`, `Pull`, `Fetch`, `GetRemoteUrl`, `ListRemotes`, `AddRemote`, `GetCurrentBranch`, `ListBranches`, `CreateBranch`, `SwitchBranch`, `DeleteBranch`, `Merge`, `Rebase`, `CherryPick`, `CreateTag`, `ListTags`, `DeleteTag` | Built |
| DotNet, `LouisAgent.Packs.DotNet` | `dotnet` | Builds, tests, runs, restores and cleans .NET projects, and lists and changes their packages | `DotNetBuild`, `DotNetTest`, `DotNetRun`, `DotNetRestore`, `DotNetClean`, `DotNetListProjects`, `DotNetListPackages`, `DotNetAddPackage`, `DotNetRemovePackage`, `DotNetSdkInfo` | Built |
| Shell, `LouisAgent.Packs.Shell` | `python`, `powershell`, `bash` | Runs a script in each interpreter, says what is installed, and installs Python packages | `PythonRun`, `PythonInfo`, `PythonInstallPackages`, `PowerShellRun`, `PowerShellInfo`, `BashRun`, `BashInfo` | Built |
| Web, `LouisAgent.Packs.Web` | `web` | Searches the web, fetches a page (its PDF's text too), reads a page after its scripts run, checks a quoted price against its page, and converts currency | `WebSearch`, `FetchUrl`, `ReadRenderedPage`, `VerifyQuote`, `ConvertCurrency` | Built |
| Leads, `LouisAgent.Packs.Leads` | `leads` | Sends a business a lead a visitor left, through Resend, or to the log when no Resend key is set | `SendLead` | Built |
| Site, `LouisAgent.Packs.Site` | `site` | Lets an agent on a website find a place, show a page, ask the visitor a structured question, and show a card, an offer or a receipt | `FindPlace`, `ShowPage`, `AskFor`, `ShowCard`, `Offer`, `ShowReceipt` | Built |
| Triage, `LouisAgent.Packs.Triage` | `triage` | Reads a service's error feed and lets a team sort a case to a department, investigate it, review it, decide it, or raise it to a person | `SortCase`, `ReportInvestigation`, `ReportReview`, `DecideCase`, `RaiseToPerson`, `ReadTriageRun` | Built |

## Screens, feeds and imports

A pack can share data beyond its tools, and the hosts show it without knowing the pack.

| Feature | What it does | Status | Where it lives |
|---|---|---|---|
| Screens | A pack names screens the admin opens; the API pages, reads, changes and runs actions on their rows | Built | `src/engine/LouisAgent.Abstractions/Packs/Screens/`, `/v1/admin/screens` |
| Screens with their own view | The Git pack's changes and branches and the Files pack's workspace are screens drawn by the pack's own web view | Built | `packs/web/LouisAgent.Packs.Git.Web`, `packs/web/LouisAgent.Packs.Files.Web` |
| Feeds | A pack's read-only data, served at `/v1/feeds` and as MCP resources | Partial: the contract and the routes are built; no pack in this repository has a feed yet | `src/engine/LouisAgent.Abstractions/Packs/IDataFeed.cs` |
| Imports | An admin uploads a file to a pack, previews it, then saves it | Partial: the contract and the routes are built; no pack in this repository has an import yet | `src/engine/LouisAgent.Abstractions/Packs/Imports/` |
| The error feed | The Triage pack reads errors from a JSON-lines file behind `IErrorFeed` | Built | `packs/tools/LouisAgent.Packs.Triage/Feed/` |
| A pack declares what it needs | Each pack says which settings and services it needs, checked at start | Planned (F66) | |

---
[Docs index](../README.md) · Related: [the catalogue](README.md), [the engine](engine.md),
[Examples](examples.md), [LouisAgent.Abstractions](../projects/LouisAgent.Abstractions.md)
