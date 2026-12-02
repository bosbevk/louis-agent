# CL87: Onto .NET 11

![CL87 Onto .NET 11: the framework named once, the Microsoft packages at 11.0, the images and CI on the 11.0 SDK, the words that name the version, and both sites live](diagrams/CL87-dotnet-11-overview.svg)

> **Plan, eight steps, approved by Louis on 2026-12-02 ("approve the plan, finish unattended").** **Branch:**
> `refactor/CL87-dotnet-11`, one pull request to `main`.

## Context

**What Louis asked.** On 2026-12-02, while FX319 to FX321 were being built: "after this is done, we need to update
to .net 11", and once they were done, "then update to .net 11".

**His picks, each on a card that day.** The target framework lives once, in `Directory.Build.props`, and each
project file loses its own line. The 31 framework packages target `net11.0` only, so a program on .NET 10, Puls
among them, moves to .NET 11 when it next takes a package. The site's claim says .NET 11, and his CV says ".NET 10
and 11".

**What .NET 11 is, read on 2026-12-02.** Microsoft's [support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)
lists .NET 11 as released on 2026-11-10, a standard-term (STS) release at patch 11.0.0, supported until 2028-11-14.
.NET 10, the long-term (LTS) release we are on, is at 10.0.15 and is supported until the same day. So the move buys
the new runtime, C# 15 and the 11.0 libraries, not a longer support window, and an STS release is supported only on
its latest patch. The [container images](https://github.com/dotnet/dotnet-docker/blob/main/README.sdk.md) have an
`11.0` tag for the SDK and for ASP.NET Core, and its default system is Ubuntu 26.04, where `10.0`'s is Ubuntu 24.04.
`Microsoft.Extensions.AI` [11.0.1](https://www.nuget.org/packages/Microsoft.Extensions.AI) carries a `net11.0`
build. The SDK on Louis's machine is already 11.0.100.

**What is pinned to .NET 10 today, counted on `main` that day.**

| Where | Count |
|---|---|
| Project files with their own `<TargetFramework>net10.0</TargetFramework>` | 143 of 143 |
| Microsoft packages whose versions follow the runtime (`Microsoft.Extensions.*`, `Microsoft.AspNetCore.*`, Entity Framework Core, `System.Security.Cryptography.Pkcs`) | 24 package names, at 10.0.12 to 10.0.15 and 10.10.x |
| Dockerfiles on `mcr.microsoft.com/dotnet/sdk:10.0` or `aspnet:10.0` | 7 |
| CI workflows with `dotnet-version: 10.0.x` | 3 files, 4 lines (`ci.yml` twice, `consume-packages.yml`, `publish-packages.yml`) |
| Tests that write a project file for a build outside the repo, with `net10.0` in it | 3 files |
| Markdown files in git that name `net10.0` or .NET 10 | 45, most of them a project doc's *Kind* line |

**The breaking changes, read that day.** Microsoft lists 68 for [.NET 11](https://learn.microsoft.com/en-us/dotnet/core/compatibility/11)
and says the list is not complete, 22 for [ASP.NET Core 11](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/overview)
and 22 for [EF Core 11](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/breaking-changes). Most
are for mobile, Native AOT, Cosmos or SQLite, which we don't use. The ones that can reach us, each checked against
the code that day, are these. `IHost.RunAsync` and `StopAsync` now throw when a `BackgroundService` fails, and the
eval runs' `RunDesk` is one. The options validation generator reports SYSLIB1205 for a validator that writes its
own `Validate`, and we have nine `[OptionsValidator]` classes. `dotnet test` needs a writable VSTest folder in a
container, and the agent's containers run `dotnet test`. Uri parsing changed, and the web pack's guards parse
addresses. Some `Microsoft.Extensions` packages are now part of the shared framework. On the web side, Blazor's
server rendering checks the antiforgery token in middleware now, which the account pages' forms go through,
Kestrel holds HTTP more strictly, and Identity compares external login keys by ordinal. EF Core 11 brings
`Microsoft.Data.SqlClient` 7.0, and SqlClient's Active Directory sign-in moved to a package of its own. No file
in the repo names an `Authentication=` keyword, but the live accounts' connection string is in the vault, so step 2
checks it there before the deploy. One change was
checked and doesn't reach us: an empty string in configuration chained with `AddConfiguration` now overrides an
earlier provider, and nothing in the repo calls `AddConfiguration`, so CL81's blank-means-none holds.

**What could not be confirmed.** Microsoft's own list says it is incomplete, so step 3 is the full suite and the
integration tests on .NET 11, not this list. Whether the seven images' `apt-get install` lines (curl, bc, git,
python3, python3-venv) install unchanged on Ubuntu 26.04 is proved by building each in step 4.

## Design

The other four pictures are left out. No type, interface or call between parts changes, and no container gains or
loses a part or a reference: each image only starts from the 11.0 base instead of 10.0.

**The framework is named once.** `Directory.Build.props` is read before every project file, and Microsoft's
[*Customize your build*](https://learn.microsoft.com/en-us/visualstudio/msbuild/customize-by-directory) calls it the
place for "default properties for projects", which a project may still override. So it gets
`<TargetFramework>net11.0</TargetFramework>`, every project file in the repo loses its own line, and a rule test
holds it so a new project can't bring the line back. One project keeps its own: the starter's web project,
`LouisAgent.Starter`, since `dotnet new louis-site` copies it into a folder that may have no `Directory.Build.props`
above it. The rule test names it as the one that does.

**The packages move with the runtime, in their own step.** The build moves first on the 10.0 packages, which run on
.NET 11, so a failure in step 1 is the runtime's and a failure in step 2 is a package's. A package the shared
framework now carries is taken out rather than kept at a version.

**What is reused.** The CI workflows, the Dockerfiles and the tests as they are, with their version changed. No new
package: every package here is one we have, at its 11.0 version.

## Namespace map

| Type | Folder | Namespace | Step |
|---|---|---|---|
| `EveryProjectTakesItsFrameworkFromTheProps` (test) | `src/tests/engine/LouisAgent.Core.Tests/Layout/` | `LouisAgent.Core.Tests.Layout` | 1 |
| The tests step 3's failures need | beside the code each one meets | its folder's | 3 |

## Steps

Each step is one commit with its test, seen failing first where it changes behaviour, and a stop after it for
Louis's review.

| Step | What | Its test |
|---|---|---|
| 1 | `net11.0` once, in `Directory.Build.props`; the line out of every project file but the starter's web project; the solution builds | The rule test, failing on 143 files first; the full suite of unit tests on .NET 11 |
| 2 | The Microsoft packages that follow the runtime at their 11.0 versions, `Microsoft.Extensions.AI` at 11.0.1; a package the shared framework now carries taken out | The full suite, and the accounts' integration tests for EF Core 11 and SqlClient 7.0 |
| 3 | Each breaking change the suites find, met in the code: `RunDesk`'s failure under the new `IHost` behaviour, SYSLIB1205, the antiforgery check on the account pages, and whatever else fails | A test per change, seen failing on .NET 11 before its fix; the integration tests in the Linux container |
| 4 | The seven Dockerfiles on `sdk:11.0` and `aspnet:11.0`; the agent's images give `dotnet test` a writable VSTest folder; `/check-a-page`'s line names `dotnet-sdk-11.0` | Each image built; the agent container runs a `dotnet test`; `FrameworkImageTests` |
| 5 | The three workflows on `11.0.x`; `consume-packages.yml` and the three outside-build tests write `net11.0` | The packages' integration tests and the dotnet pack's integration tests, locally and in CI |
| 6 | The words: each project doc's *Kind* line, the architecture's constraints and deployment pages and their pictures, the guides that ask for the .NET 10 SDK or show a `net10.0` project file, the site's `SiteFacts` claim (".NET 11 on Windows and Linux", with `/write-the-copy`), and the CV's ".NET 10 and 11" | The docs' tests, `DocDiagrams --check`, and the site's tests that pin its claims |
| 7 | The pull request: `main` merged in, the full suite, CI green, merged on Louis's word; the deploy, then both sites looked at live with `/check-a-page` | The release workflow's result, and the two sites answering |
| 8 | The write-up and the records: the work log's done row, the plan's lasting parts in the docs, the plan deleted | `WriteUpsTests`, `WorkLogTests` |

The plan stops after step 1 if the solution can't build on .NET 11 without changing more than one project's code,
and that is put to Louis before step 2.

## Verification

The rule test and the full suite of unit tests on .NET 11 after each step. The integration tests in the Linux SDK
container (`mcr.microsoft.com/dotnet/sdk:11.0`) before the pull request, since CI runs them on Ubuntu. Each image
built and started locally. No paid run: no prompt, tool text or model call changes, and the recorded evals replay
for free.

**Done when** every project builds and runs on .NET 11 from one line in `Directory.Build.props`, the starter's web
project being the one that names its own; no package that follows the runtime is left at 10.0; the full suite and
the integration tests pass in CI; the seven images build on the 11.0 base; both sites run on .NET 11 after the
deploy and answer; and no doc, picture or claim says .NET 10 where it means the version we build on.

## Concepts

Step 1 teaches where a build's defaults live and how a rule test keeps them there. Steps 2 and 3 are reading a
platform's breaking changes against your own code, and proving each one that reaches you with a test. Step 4 is a
container's base image as a dependency, and step 7 a release as a change that is checked live. All of it sits in
skill 18 of [GOAL.md](../GOAL.md), testing and shipping.

## Approved during the build

**2026-12-02, step 3, Blazor's input ids.** On .NET 11 Blazor's input components write an `id` from the bound field's
name, `id="Value"` on every field of ours. Louis's pick: "no id as before, with one correction: only three controls
need it, not five". `CheckField`, `ChoiceField` and `NumberField` pass `id="@null"`; `FileField` and `MenuFile` use
`InputFile`, which writes no id. "All six goldens should pass unchanged. If any golden moves, stop and show it."

**2026-12-02, before the merge.** Louis's pick: "Review first". `/review-the-code` runs on the pull request's last
push in a fresh session, and its findings are fixed before the merge.
