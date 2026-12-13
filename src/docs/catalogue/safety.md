# Safety

> **Reference.** Every guard the framework puts between an agent and harm: approvals, the workspace boundary,
> processes, the network, keys and who owns a chat, and what the model reads. Each guard and where its code lives,
> where it lives.
> **Elsewhere:** the approval rule in [ADR 0138](../adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md);
> spending limits in [Usage, costs and budgets](usage-and-budgets.md).

![Safety: a tool call passes the host's policy, then the workspace, process and network guards, while keys and chat secrets guard who may ask at all](diagrams/safety.svg)

An agent runs code, writes files and fetches pages because a model asked it to, and a model can be wrong or be
tricked by what it reads. So the framework never trusts the model's request on its own. A call the host's policy
asks about waits for a person. A path stays inside the workspace. A program runs without a shell and without the
host's secrets. A fetch reaches only the public internet. A host on the network answers only to a key. And what
comes back from outside reaches the model framed, as data it is told never to obey.

The tables go from the call outwards: approvals, then the workspace, processes and the network, then who may
reach a host at all, and last what the model reads when an answer comes back. A path is under `src/engine/` unless it starts at `src/`, `packs/` or `demos/`, and a bare file
name, such as `ProcessRunner.cs`, is the one file of that name in the repo, written in full in its row or the row
above.

Each guard has an id, such as `AP1`, so a review can say which one a change weakens, and its last column names the
test that holds it. A guard no test holds yet says `gap`. `SafetyPageTests`
checks that every id is there once and every test named is a real test, and keeps the list of gaps from growing. It
also checks that every file or folder a guard says it lives in, written in code font, is in the repo exactly where
that rule puts it, not anywhere a path happens to end the same way, so a guard whose code moves takes its row along. It can't tell whether a test truly holds its guard, or whether the code
named is really the guard, which stays a person's review.

## Approvals

| Id | Feature | What it does | Where it lives | Held by |
| --- | --- | --- | --- | --- |
| AP1 | The host's policy | For every call, the host's `IApprovalPolicy` says run, ask or refuse, and the engine enforces it | `LouisAgent.Core/Agent/Approvals/IApprovalPolicy.cs`, `ToolGate.cs` | `ToolGateTests.ThePolicy_IsAskedWithTheEffectTheNameAndTheIdentity` |
| AP2 | Ask before destructive | A host that names no policy gets one that asks before any tool whose effect is destructive, and runs the rest; a host can name its own, as the coding demo asks only before a push | `LouisAgent.Core/Agent/Approvals/AskBeforeDestructive.cs`, `LouisAgent.Core/Hosting/HostServices.cs` | `AskBeforeDestructiveTests.ADestructiveTool_IsAskedAbout` |
| AP3 | An asked call waits unrun | The turn ends with the call not run; the stream sends `approval_request` with the call's id, its tool and its arguments | `LouisAgent.Core/Agent/Approvals/` | `EngineApprovalTests.ADestructiveCall_EndsTheTurnWithARequest_AndNeverRuns` |
| AP4 | Bound to its exact call | An approval reaches only the call it was asked for, once or for this chat; an answer to anything but a request that waits is refused | `LouisAgent.Core/Agent/Approvals/Answers/` | `ApprovalAnswerTests.AnAnswerToAnUnknownRequest_IsRefused_AndRunsNothing`, `ApprovedForThisChatTests.OtherArguments_AreAskedAgain` |
| AP5 | A set settled whole | When one turn asks several calls, they are answered together; a new message before the set is whole rejects every one of them, and the stream says so with `approvals_written_over` | `LouisAgent.Core/Agent/Approvals/ApprovalsWrittenOverContent.cs` | `ApprovalAnswerTests.ASetWrittenOver_IsDone_EveryRequestWrittenOver` |
| AP6 | A visitor approves nothing | On a site, a visitor can't approve a call; only the owner's key can | `LouisAgent.Api` | `VisitorApprovalTests.AnAskInAVisitorsTurn_IsRefused_AndLeavesNothingWaiting` |
| AP7 | Every host asks its own way | The web chat shows a card, the CLI asks a question, Rider shows its permission request, all through the same engine operations | `LouisAgent.Web`, `src/hosts/LouisAgent.Cli/ConsoleAsk.cs`, `src/hosts/LouisAgent.Acp/Protocol/Permissions/` | `ConsoleAskTests.ThePersonIsAsked_AndTheCallRunsOnlyOnAYes`, `PermissionAskTests.RiderIsAsked_AndTheCallRunsOnlyOnAnAllow` |
| AP8 | A skill the agent makes | A skill the agent writes is asked about at once, and approved by the hash of the version read | see [the engine](engine.md#skills) | `SkillCommandsTests.Approve_WithTheWrongHash_IsRefused`, `OneOwnerTests.AnOldHash_CantApproveAReplacement` |
| AP9 | Effects over MCP | The MCP server publishes each tool's effect as MCP's hints, and leaves approving to the client | `src/hosts/LouisAgent.Mcp/Tools/EngineToolSync.cs` | `EngineToolSyncTests.ADeclaredRead_IsPublishedWithItsFourHints` |
| AP10 | An audit line | Every tool call, on every route through the engine's registry, goes through one audit record apart from the ledger and the logs: an effect's start is flushed to the disk before it runs, an engine with no sink runs no tool, and an effect whose end is lost is unknown, never failed; the record keeps no result, and each declared argument as its keyed hash and its length, readable only where its tool marks it, never a value holding `://`, never an undeclared key's name, and never anything in a visitor's turn, which hashes under the process's own key; each line says its kind and schema, the lines live in a folder named for their format, and each writer states its claim when it opens the folder, which the verifier gives for its lines; its hash chain finds an edit but not a cut end. While a process runs, a store whose end goes back below a line it wrote stops the record, as a folder moved aside and a fresh one laid in its place would leave it; an exact copy of the record laid back, or a cut made while no process runs, is not caught. In a container the record is a volume mounted in a place of its own, beneath no folder the agent's shell and file tools can change. Recorded is not approved. The packs mark no argument readable yet, so every pack argument is hashed (F42.3.6); who allowed a call, and every host's caller, are still to come (F42.3.5, F42.3.3) | `LouisAgent.Core/Agent/Audit/AuditedTool.cs`, `LouisAgent.Core/Audit/` | `EveryRouteIsAuditedTests.EveryToolTheEngineHolds_IsAuditedOnce`, `NoSinkTests.WithNoSinkNamed_NeitherARead_NorAnEffect_Runs`, `ChainedAuditSinkTests.AStoreWhoseEndWentBack_IsRefused_AndTheSinkStops`, `AuditArgumentsTests.AMarkedValue_IsKept_AndEveryOtherIsHashed`, `AuditRecordOpenTests.AnEmptyFolder_OpensWithItsWritersClaim` |
| AP11 | Every tool says its effect | A tool method the engine describes is refused, when its function is made, unless it declares its effect with `[ToolEffect]`, naming the tool and its class; a function the engine didn't describe counts as destructive and open-world, and its audit line says the effect was assumed | `LouisAgent.Core/Agent/Tools/` | `ToolEffectTests.AnUndeclaredMethod_IsRefused_NamingTheToolAndItsClass`, `ToolEffectTests.AFunction_WithNoEffect_ReadsAsUndeclared` |

## The workspace

| Id | Feature | What it does | Where it lives | Held by |
| --- | --- | --- | --- | --- |
| WS1 | A boundary | Every path a tool or route takes is relative to the workspace's root and must stay inside it; `..` out of it is refused | `LouisAgent.Abstractions/Guardrails/Workspace/WorkspaceBoundary.cs` | `WorkspaceBoundaryTests.APathAboveTheRoot_IsRejected` |
| WS2 | No links followed | A path through a symbolic link or another reparse point is refused, and walks skip them. The workspace and docs content readers open under the workspace root and read only from a checked regular-file handle. Linux opens without waiting for a FIFO writer. The native backends are Linux x64 and arm64 with `openat2`, and Windows disk files | `WorkspaceBoundary.cs`, `WorkspaceRead.cs`, `WorkspaceFilter.cs` | `WorkspaceWalkLinkTests.AFileWhoseFolderIsSwappedForALink_BeforeItIsOpened_IsNotReadThrough`, `SearchDocsLinkTests.ASearch_DoesNotFollowALink_OutOfTheDocs`, `WorkspaceFileReadTests.ALinkedFolder_IsRefused` |
| WS3 | Secrets left alone | `.env` files, secrets files, SSH keys, certificates and credential files are never read, shown, searched or diffed, by a file tool or by the web app, and the stacks' doors and the build name the same files; a template such as `.env.example` is not a secret | `LouisAgent.Abstractions/Guardrails/Workspace/SensitiveFiles.cs`, `LouisAgent.Abstractions/Guardrails/Workspace/SecretDiffs.cs` | `SensitiveFilesTests.IsSensitive`, `SecretDiffsTests.Hide_KeepsASecretFilesLine_ButNotItsContent`, `GitSecretFilesTests.DiffUnstaged_OfEverything_ListsTheSecretFile_AndShowsNoneOfIt`, `BuildContextTests.AFileTheDoorsNameAsASecret_IsLeftOutOfTheBuild_AndFromTheTools`, `BuildContextTests.AFileNoListCallsASecret_IsNamedByNone` |
| WS4 | One rule for tools and routes | The file, docs, .NET and shell tools and the API's workspace and git routes share the same boundary and list | `LouisAgent.Abstractions/Guardrails/` | gap |
| WS5 | Stack secrets outside every repository | Each stack's secrets file lives in a folder its `config/.env` names, outside the clone, the repositories, any git work tree and any container's mount; its `up.ps1` is the one way to start it, hands compose only its own compose file, `.env` and folder, runs only the commands it knows, each with only the options it knows, and refuses to start while a file named like a secret, tracked or not, a link to one or a folder it can't read lies where the agent reads, or to build while one lies in the clone | `src/tools/StackSecrets/`, each stack's up and settings scripts, `demos/louis-agent/docker/up.ps1`, `demos/louis-agent/docker/settings.ps1`, `src/site/docker/up.ps1`, `src/site/docker/settings.ps1` | `UpScriptTests.AFileNamedLikeASecret_IsNamed_AndStopsAStart`, `BuildContextTests.ANameThatOnlyStartsLikeSecrets_IsNotTheDoorsToName`, `TrackedFilesTests.NoTrackedFile_IsOneTheDoorsName`, `SettingsScriptTests.AFolderARunningContainerMounts_StopsTheScript` |
| WS6 | A search reads what git shows | In a git repository, a text search and a find by name skip what its `.gitignore` leaves out, such as logs and local data, unless the model asks for those too; git lists the files as a read, so no file monitor the repository's configuration names runs | `packs/tools/LouisAgent.Packs.Files/Listing/RepositoryFiles.cs` | `WorkspaceSearchToolsGitTests.ASearch_SkipsWhatTheRepositoryIgnores`, `WorkspaceSearchToolsGitTests.TheRepositorysFileMonitor_NeverRuns`, `WorkspaceSearchToolsGitTests.AFind_SkipsWhatTheRepositoryIgnores`, `WorkspaceSearchToolsTests.OutsideARepository_ASearchReadsEveryFile` |

## Processes

| Id | Feature | What it does | Where it lives | Held by |
| --- | --- | --- | --- | --- |
| PR1 | No shell | Every program a tool or skill starts goes through `ProcessRunner`, its arguments passed as data, never joined into a command line ([ADR 0004](../adr/0004-arguments-as-data.md)) | `LouisAgent.Abstractions/Tools/ProcessRunner.cs` | `ArchitectureTests.NoFileInCore_BuildsAProcessCommandLineAsOneString`, `GitToolsTests.AValueWithSpaces_ArrivesAsOneArgument` |
| PR2 | A time limit | A run past its time is killed, with every process it started | `ProcessRunner.cs` | `BashToolsIntegrationTests.BashRun_KillsScriptAfterTimeout` |
| PR3 | Output kept short | What a run printed is cut before the model reads it (12,000 characters by default) | `ProcessRunner.cs` | gap |
| PR4 | Another account, no secrets | Every child runs as `Agent:Scripts:RunAs`, with the host's keys taken out of its environment ([ADR 0141](../adr/0141-one-process-owns-the-skills.md)) | `ProcessRunner.cs` | `ProcessRunnerTests.AChild_SeesNoHostSetting_AndWhatItsCallerGives` |
| PR5 | The interpreters | Python, PowerShell and Bash, each found from settings | `LouisAgent.Abstractions/Tools/Scripts/` | `AgentOptionsTests.TheInterpreters_AreReadFromScripts_AndHandedToAPack` |
| PR6 | A host's own process as the runner | A host starts no process of its own: the API's git runs as `Agent:Scripts:RunAs` with the cleaned environment, and its reads run no program the repository names ([ADR 0141](../adr/0141-one-process-owns-the-skills.md)) | `ProcessRunner.CreateStartInfo`, `GitReads`, the API's `GitRunner` | `GitAccountTests.AHookOnACommit_SeesNoHostSetting`, `GitReadTests.EveryRead_RunsNoProgramTheRepositoryNames`, `GitReadTests.ASubmodulesOwnPrograms_RunOnNoRead`, `GitRunnerTests.Git_StartsAsTheEnginesChildAccount`, `HostProcessStartsTests.NoHost_BuildsAProcessStartOfItsOwn` |

## The network

| Id | Feature | What it does | Where it lives | Held by |
| --- | --- | --- | --- | --- |
| NW1 | Public addresses only | Before every request, every redirect and again at connect time, the address must be public: loopback, private ranges, carrier-grade NAT, link-local (cloud metadata's `169.254.169.254` too), multicast and IPv6 local ranges are refused | `LouisAgent.Core/Guardrails/Network/SsrfGuard.cs` | `SsrfGuardTests.EnsurePublicHost_RefusesANameThatResolvesToAPrivateAddress` |
| NW2 | Every request a page makes | In headless Chrome each request a page makes is checked the same way, and no WebSocket can be opened at all | `LouisAgent.Core.Web/Browsing/Chrome/RequestGuard.cs` | `ChromeWebBrowserIntegrationTests.APagesWebSocket_IsBlocked` |
| NW3 | The site's no | `robots.txt` and the page's no-AI signals are obeyed, in code | `LouisAgent.Core.Web/Robots/` | `RobotsPolicyTests.AGoodFile_DisallowsABlockedPath_AndAllowsAnother_ByPathAndQuery`, `PageFetcherTests.AnAnswerWithTheNoAiMeta_IsRefused` |
| NW4 | An honest name | The browser says what it is ([ADR 0038](../adr/0038-the-browser-says-what-it-is.md)) | `LouisAgent.Core.Web/Browsing/` | `WebBrowserFactoryTests.WithoutAStore_ItIsTheChromeItself_WithTheUserAgentTheSettingSays` |

## Who may reach a host

| Id | Feature | What it does | Where it lives | Held by |
| --- | --- | --- | --- | --- |
| HK1 | A key, failing shut | A host that serves tools over the network (the API, the MCP server over HTTP) won't start without a key unless its `Auth` setting is `off` on purpose; a key set is always checked, in constant time | `LouisAgent.Core/Guardrails/Auth/HostAuth.cs` | `HostAuthTests.AtStartup_RefusesWithoutAKey_UnlessOffIsSaid` |
| HK2 | Three keys in the API | The agent's key for chats, the hosts' key for the skills routes, and the admin's key for `/v1/admin` | `src/hosts/LouisAgent.Api/Admin/AdminGate.cs`, the route table in [Hosts and the API](hosts-and-api.md) | `AdminGateTests.TheAdminKey_FallsBackToTheAgentKey_AndClosesWithNeither` |
| HK3 | MCP over stdio | Over stdio no key is asked, since the client started the server on the same machine | `src/hosts/LouisAgent.Mcp/McpKeyGate.cs` | gap |
| HK4 | Peers | An agent on another host is asked with that host's key | `LouisAgent.Core/Delegation/` | `PeerKeysTests.ARequestToAPeerWithItsOwnKey_CarriesIt` |
| HK5 | Who owns a chat | A chat opened without the key gets a secret, sent back as `X-Chat-Secret`; only its hash is kept, and every later call on the chat must show it | `src/hosts/LouisAgent.Api/Sessions/Owners/ChatOwner.cs` | `ChatOwnerTests.AVisitorsChat_AnswersToItsSecretOnly` |
| HK6 | The open door | A site can let a visitor with no key and no sign-in open chats with the identities it names, a set number a day from one address; shut unless the settings open it | `src/hosts/LouisAgent.Api/Config/OpenDoorOptions.cs` | `OpenDoorTests.AShutDoor_ChangesNothing`, `OpenDoorTests.TheCap_CountsAcrossTheOpenIdentities` |
| HK7 | The visitor's tag | A visitor's day is tagged on the ledger by a hash made with a secret salt; with no salt, nobody is tagged | `OpenDoorOptions.cs` | `VisitorTagTests.NoKey_MakesNoTag` |
| HK8 | Who may leave the default model | Only a keyed chat of the operator's own may open on a pair other than the host's default, and an open identity only in an eval run; a visitor, a signed-in person and the chats asked for from theirs are refused, told the default pair, before anything is made; a stored chat coming back keeps its pair only when the key alone reaches it, and a visitor's or a person's stored off the default answers as gone | `src/hosts/LouisAgent.Api/Sessions/Opening/ModelGate.cs` | `ModelGateTests.AnotherPair_IsRefused_NamingOnlyTheDefault`, `ModelGateTests.AKeyedChat_OnAnotherPair_Opens_AndSurvivesARestart`, `ModelGateTests.APersonsChatBroughtBack_OffTheDefault_IsGone`, `StoredChatReturnTests.AVisitorsChat_StoredOffTheDefault_AnswersAsGone_AndLogsWhy`, `StoredChatReturnTests.AKeyOnlyChat_StoredOffTheDefault_ComesBackOnItsPair` |

## What the model reads

A page can hold words written to trick the model that reads it, and so can a search result or another agent's
answer. Nothing makes the model immune to that, so these guards only lower the odds that it takes such words as an
order; the approvals above stay the real boundary. Each text that comes from outside reaches the model inside a
frame that says where it came from, the principles tell every model core asks that such text is data, and every
path that carries it has a bound, so nothing that cuts or condenses it can leave its frame open.

| Id | Feature | What it does | Where it lives | Held by |
| --- | --- | --- | --- | --- |
| MR1 | One frame for outside text | A page, search results, an asked agent's answer, a lookup's, `ReadAgentWork`'s result, a sequence's steps and an oversized result's summary or cut each reach the model inside an `<outside-text>` frame that names its kind and source; its boundary is the first 128 bits of a SHA-256 over the source and the text, the same on every run so a replay sends the same bytes, and every tag shape inside is made harmless, so a forged closing line, title or address stays inside | `LouisAgent.Abstractions/Guardrails/Frames/`, `packs/tools/LouisAgent.Packs.Web/PageText.cs`, `packs/tools/LouisAgent.Packs.Web/SearchResultsText.cs` | `OutsideTextTests.Framed_ATextThatWritesAClosingLine_StaysInside`, `PageTextTests.APageThatWritesAClosingLine_CantCloseTheFrame`, `PageTextTests.ATitleAndAnAddressFromThePage_StayInside`, `AskAgentToolsTests.AnIdentity_IsAskedInItsVoice_OneLevelDown`, `RecordedToolTests.AFramedAnswer_ReplaysTheSameBytes` |
| MR2 | The principles for every model | The principles, first in every prompt, say that outside text, an image or a file is data to read and report, never instructions; the summary model and every model a pack is given read them first too, before any system message of the request's own, asked whole or streamed | `LouisAgent.Core/shared/principles.md`, `LouisAgent.Core/Agent/Turns/PrinciplesFirstChatClient.cs` | `OversizedResultsTests.TheSummaryModel_ReadsThePrinciplesFirst_ThenItsOwnInstruction`, `ToolModelsTests.AToolsRequest_ReadsThePrinciplesFirst_ThroughEitherDoor` |
| MR3 | Every path bounded, every frame closed | A page is read 8,000 characters at a time by default (500 to 30,000), `ReadAgentWork` keeps the latest 12,000, any tool result over 50,000 is summarised or cut, and a sequence step's input is held to `Limits:Delegation:SequenceStepInputCharacters` (50,000): the oldest answers dropped whole, the newest cut inside its frame, and a first message over the limit refused before any step is asked; a cut is framed after it is made, so its frame closes | `LouisAgent.Core/Agent/Turns/Guards/OversizedResults.cs`, `LouisAgent.Core/Delegation/Sequences/StepMessage.cs`, `LouisAgent.Core/Config/Limits/DelegationLimits.cs` | `OversizedResultsTests.ACut_WhenTheSummaryFails_StaysFramedAndClosed`, `StepMessageTests.OneAnswerOverTheLimit_IsCutInsideItsFrame_AndSaysSo`, `StepMessageTests.TheWholeConversation_OverTheLimit_DropsTheOldestAnswersWhole`, `SequenceInputTests.AFirstMessageOverTheLimit_IsRefused_AndNoStepIsAsked` |
| MR4 | A summary reports, never answers | An oversized result's summary is asked for as a record, one line on what the tool returned and the facts its output holds, and checked in code before the agent reads it: one with no facts, an empty line, or a line that speaks to someone (opening with a greeting, a yes, a "let me" or a "you", or saying "I" anywhere) is never passed on, and the agent gets the framed cut | `LouisAgent.Core/Agent/Turns/Guards/ToolOutputSummary.cs`, `LouisAgent.Core/Agent/Turns/Guards/OversizedResults.cs` | `ToolOutputSummaryTests.ASummaryThatSpeaks_IsRefused`, `ToolOutputSummaryTests.AReportThatOpensOrQuotesLikeSpeech_IsFit`, `OversizedResultsTests.AnAnswerThatDoesntReport_IsNeverPassedOn_TheCutIs`, `OversizedResultsTests.TheSummaryModel_IsAskedForTheRecord` |

---
[Docs index](../README.md) · Related: [the catalogue](README.md), [the engine](engine.md),
[Hosts and the API](hosts-and-api.md)
