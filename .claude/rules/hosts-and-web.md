---
paths:
  - "src/hosts/**"
  - "src/web/**"
  - "src/site/**"
  - "packs/web/**"
  - "demos/*/hosts/**"
  - "demos/*/web/**"
---

# Hosts and web apps: the how of every rule

Loaded when a file of a host or a web app is read or edited: under `src/hosts/`, `src/web/`, `src/site/`,
`packs/web/`, or a demo's `hosts/` or `web/`. A `.razor` file loads `razor.md` too, and a `.cs` file `csharp.md`.

The rules come in this order: a host's own texts, a web app's folders, a page and its components, and running a
host from Rider.

## Each host's own texts

- **A host keeps its own texts in its project's `Messages/` folder**, named for the host, as `AcpLogMessage`,
  `CliUserText`, `OrchestratorToolMessage` and `ProbeUserText` are. Core can't know them.
- **`HostMessageEnumTests` checks them from source.** Every member has a `[Description]` template, and its braces
  are well-formed named holes.
- The message rule itself is in core's guide, under
  [Messages and logging](../../src/engine/LouisAgent.Core/CLAUDE.md#messages-and-logging). Hosts staying thin is
  under its [Project layout](../../src/engine/LouisAgent.Core/CLAUDE.md#project-layout).

## A web app's folders

A web app is a site such as `LouisAgent.CodeReview` or `LouisAgent.Site`. The framework's web, `LouisAgent.Web`,
is the library they are built on, and it follows the same rules.

- **Blazor's three folders stay**: `Pages/`, `Layout/` and `Components/`. Inside `Components/` there are
  subfolders by concern. The site has `Cv/`, `Guide/`, `Landing/`, `Showroom/` and `Trust/`.
- **C# goes in a folder per concern**, one type per file, with the namespace equal to the folder path. The
  framework's web has `Api/`, `Chats/`, `Usage/`, `Storage/` and `Text/` among its folders. The site has `Content/`
  and `Resumes/`.
- **No `Services/` and no `Models/`.** Each names a kind of thing, not a concern.
- **`_Imports.razor` carries a `@using` per folder the pages use.**
- **The framework's chat types are in `Chats/`, not `Chat/`.** A namespace named like a type shadows the type for
  every file under its parent.

## A page and its components

- **A page keeps its layout and hands each piece to a component.** State flows down as parameters and up as
  `EventCallback`s. A component never reaches into its page.
- **A `.razor` holds markup only.** Its C# is the `X.razor.cs` code-behind, a `partial class` in the folder's
  namespace. Logic that needs no component (text, search, matching, formatting, sums) is a plain class in a
  concern folder, with NUnit tests. `RazorHasNoCodeTests` holds it.
- **A string parameter is passed as `@Value`, never `Value`.** Razor reads the bare name as a literal.
- **A turn's life is the shared `ChatRunner`**: the draft, the session, the stream and the save. Never a page's
  own copy.

## Running a host from Rider

- **A program's `appsettings.json` names every setting at its default**, and `appsettings.Development.json` holds
  only what a local run changes, as paths relative to the project folder, such as `"Agent": { "LogDirectory":
  "../../logs" }`. A setting the container is given goes in the development file too, so a debug run sees what the
  container sees.
- **A launch profile holds only the environment's name**, `ASPNETCORE_ENVIRONMENT` for a web host and
  `DOTNET_ENVIRONMENT` for a console one, so the development file is read, and a setting that differs between two
  profiles, such as the MCP server's transport. The program's settings test fails on a key its appsettings.json
  doesn't name.
- **A local run's secrets are the developer's user secrets**, one store this repository's programs share
  (`<UserSecretsId>louis-agent</UserSecretsId>`), set with `dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey"
  … --id louis-agent`; never in a file of the repository. Three keep their own: the two sites,
  `louis-agent-site` and `louis-agent-framework`, since each holds keys of its own that its release puts in the
  vault, and the starter, `louis-agent-starter`, so a site copied from it never reads this repository's keys.
- **It listens on a port beside the container's**: 5071, 5081, 5091.

## Themes

The framework's themes are in `LouisAgent.Web.Themes`. A site adds one of its own as the code-review app adds
retro. Adding one there is in that app's guide, under
[Add a theme](../../demos/louis-agent/docs/guides/change-the-web-app.md#add-a-theme).
