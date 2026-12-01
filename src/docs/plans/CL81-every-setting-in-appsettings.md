# CL81 Every setting in appsettings, and every limit a setting

![CL81: each area's settings and limits in an options record of its own, with appsettings.json as their defaults, an environment variable over it, checked at start](diagrams/CL81-every-setting-in-appsettings-overview.svg)

> **Plan, approved by Louis on 2026-12-01.** One cleanup, one branch (`refactor/CL81-limits-as-settings`), one pull
> request: Louis, 2026-12-01, "one big CL81", over the development guide's ten steps to a plan.

## Context

**What Louis asked.** CL81 came from his pick "one cleanup for every limit": every hard-coded limit a host should
tune made a setting, checked at the host's edge, zero and negatives refused, today's values as the defaults. On
2026-12-01 he said "start CL81", chose the scope, the shape and the package (below), then widened it: "I want to move
all to appsettings, can we run a script to generate the env for docker?", "appsettings must be default", "yes all
settings", "one big CL81", and "finish unattended".

**What is there today.** About a hundred limits are constants in the code, and about a hundred settings are read by
hand from the environment: core's in `AgentOptions.FromEnvironment` and `LlmOptions.FromEnvironment`, each host's and
each pack's in an options class of its own with `FromEnvironment` (`AccountsOptions`, `LeadsOptions` and the like),
the rest by `Environment.GetEnvironmentVariable` where they are used. A bad value mostly falls back to its default
without a word. No project has an `appsettings.json`: a host reads `config/.env` files (`HostEnvironment.Load`), the
compose files' `environment:` blocks, and in Azure the apps' yamls, their secrets from the vault `puls-keys`. The
engine is built by `AgentHost.Build`, which `AddLouisAgent` calls from a function it registers.

**What was read on 2026-12-01.** Microsoft's [options pattern](https://learn.microsoft.com/dotnet/core/extensions/options),
its [validation source generator](https://learn.microsoft.com/dotnet/core/extensions/options-validation-generator) and
[`AddOptionsWithValidateOnStart`](https://learn.microsoft.com/dotnet/api/microsoft.extensions.dependencyinjection.optionsservicecollectionextensions.addoptionswithvalidateonstart):
options are checked when first read unless `ValidateOnStart` asks for it at start; the generator writes an
`IValidateOptions<T>` from data-annotation attributes. `Host.CreateApplicationBuilder` and `WebApplication.CreateBuilder`,
which every host program uses, load `appsettings.json`, then `appsettings.{Environment}.json`, then the environment,
each over the one before. Core references `Microsoft.Extensions.Hosting.Abstractions`, which brings
`Microsoft.Extensions.Options` but not the binder. Every launch profile runs `Development`; the containers name no
environment, so they run `Production`.

## Louis's picks, 2026-12-01

- **Scope: everything a host runs.** Every setting, and every limit on the list he went through: the engine's, web
  access's, the API's and its web's, and each pack's. A limit a tool's description states stays true, fixed or shown
  from the setting. F10's limits per role and per session, when they come, narrow the host's value.
- **Shape: Microsoft's options pattern.** Each area's settings and limits are a record with its defaults and the range
  each value must fall in, bound from configuration, checked at start by a generated validator, read as `IOptions<T>`.
- **Package: the binder in core.** `Microsoft.Extensions.Options.ConfigurationExtensions` 10.0.13 in `LouisAgent.Core`,
  so `AddLouisAgent` binds every record in one place.
- **appsettings, the default.** Each host program has `appsettings.json`, every setting's default, committed, and
  `appsettings.Development.json` for local runs. An environment variable is over both. A secret is never in either:
  locally it stays in the git-ignored `.env.secrets`, in Azure in the vault.
- **A script for docker.** One script writes the env file a compose file reads, and the env block of an Azure app's
  yaml, from a program's `appsettings.{Environment}.json`, so the appsettings files are the one source.
- **Every setting in the file.** Approved with: "every setting possible must be in the file in order for me to know of
  them". `appsettings.json` names every setting a host may be given, a secret too, its value empty, so the file is the
  list of what can be set.
- **Keys in sections, the .NET way.** One section per record, `"Agent": { "MaxDepth": 4 }`, `"Limits": { "Turns":
  { "ToolRounds": 10 } }`; the environment overrides with `Agent__MaxDepth`. Every compose file, yaml and vault
  reference takes the new names, which the script writes.
- **An ADR.** "Yes, write it": ADR 0139, a host's settings are options, appsettings their defaults.

## Design

**One shape for every setting.** An area's settings are an options record (`AgentSettings`, `LlmSettings`, `ApiSettings`,
a pack's `LeadsOptions`), each value an init property with its default, bound from its section of configuration. Its
limits are a record beside it (`EngineLimits` in four parts, `ApiLimits`, a pack's limits on its options). A host's
program says nothing about them: `AddLouisAgent` binds core's, the API's and every pack's it is given, with
`ValidateOnStart`, so a bad value stops the host before it serves and names its key. A pack declares its options type,
and the builder binds it from the pack's section (ADR 0137: a pack's settings are the host's).

**How it reaches the engine.** The function `AddLouisAgent` registers to build the host's context reads the bound
records from the container and hands them to `AgentHost.Build`, in place of `FromEnvironment`; `AgentEngineParts`
holds the limits. A host built by hand, the orchestrator demo and the usage probe, binds its own configuration the same
way, from the same records.

**The script.** `src/site/deploy/settings.ps1`, beside the deploy script, reads a program's appsettings for an
environment and writes `KEY=value` lines for its compose env file, or the yaml's `env:` entries, leaving out what a
secret holds; `deploy.ps1 update` uses it, so a yaml never lists a value twice.

**The limits** are those of CL81's list, today's values the defaults (the full table is in the write-up when the work
closes): the engine's turns (tool rounds 10, output tokens 16,000, cut-off continuations 3, an oversized result 50,000
characters and its summary's input 200,000), delegation (depth 4, the sub-session budget 80,000, asks 3 and lookups 16
a turn, a lookup's 2 minutes, 3 open sub-sessions, peers' 5 minutes and 10 seconds, `ReadAgentWork`'s 12,000), the
model and host (retries 2, a local model's 10 minutes, a skill script's 60 seconds, 16 engines, the shutdown's 30
seconds, the URL and flush waits), web access (a page's 5 MB, written twice today, 5 redirects, 4 pages at once, a
page's 30 s load and 10 s settle), the API and its web (idle sessions 4 hours, files 10 MB and 20 MB, imports 20 MB, a
workspace file 1 MB, a diff 500,000, git 30 s, page text 6,000, a tag 200, an eval's turn 10 minutes, the place search,
the attachment, written three times), and each pack's output, time and size caps. Left fixed as facts: the skill
format's lengths, prices per million tokens, characters per token, the cache's five minutes, ACP's and Rider's waits,
the SDK's retry waits, a search's five tools, and what a screen shows.

**What is reused.** Microsoft.Extensions.Options and its generator, the BCL's `[Range]`, the builder's catalogue of
packs, `deploy.ps1`'s table of apps. The interface picture shows who makes, holds and reads the records; the
architecture, communication and objects pictures are left out, since no host, call or held object changes shape
beyond it.

![CL81 the interface design](diagrams/CL81-every-setting-in-appsettings-interface-design.svg)

## Steps

Each one commit with its test, seen failing first; a docs-only step has none.

1. **The proof.** The package in core; a test binds a record from appsettings and the environment with
   `ValidateOnStart` and a generated validator: a 0 stops a host's start naming its key, a missing key keeps its
   default, the environment is over the file. A console host finds its appsettings beside its program. The plan stops
   here if any of it doesn't hold.
2. **Core's settings bound.** `AgentOptions` and `LlmOptions` become records bound by `AddLouisAgent`, in sections,
   checked at start; `FromEnvironment` goes; the `.env` loader keeps only the secrets file.
3. **The engine's limits.** `EngineLimits` in its four parts, bound and checked, carried into `AgentEngineParts`.
4. **The turns' and delegation's limits read from it**, each constant gone, each with a test that a value other than
   the default reaches its part.
5. **The model's, the host's and web access's limits read from it**, the page's size one value.
6. **The hosts' settings bound.** The API's, the accounts', the evals', the ACP and MCP servers' and the sites'
   options, and `ApiLimits` with its repeated values made one, the browser reading the attachment limit from the API.
7. **The packs' settings and limits.** Each pack's options bound from its section by the builder, its limits on them,
   its tool descriptions true.
8. **The appsettings files.** Every program that calls `AddLouisAgent` (the two site APIs, the coding API, CLI, ACP and
   MCP hosts, the starter's API and its template) gets both files with every setting's default, copied to its output
   and its image.
9. **The script.** `settings.ps1` writes the compose env files and the yamls' env blocks; the compose files, the yamls
   and `deploy.ps1` use what it writes; the old names go from every `.env` example.
10. **The docs.** SETUP's settings, every project doc and guide that names a setting, the deploy guide, the ADR on
    Louis's yes; the TODO, the work log and the write-up close CL81.

## Verification

The tests of every project a step touches, the rule tests, and the full unit suite before the pull request. By hand:
a site run locally with a setting at 0 refuses to start and names it; the script's output for production compared
with what the Azure apps hold today, `deploy.ps1 update` run only on Louis's word. No paid run.

**Done when:** every setting is read from configuration through an options record and every limit on the list from
its limits record; a bad value stops the host naming its key; appsettings.json holds every default and no secret;
the script writes the compose and Azure env from it; the defaults match today's behaviour.

## Concepts

Configuration as a contract checked at the edge: the options pattern, validation at start, defaults that keep
behaviour unchanged, one source for every environment. Skill 18 in [GOAL.md](../GOAL.md), testing and shipping.

## Approved during the build

- **2026-12-01, step 2, the model profiles: "Sections in appsettings".** `"Llm": { "Profile": "anthropic", "Profiles":
  { "anthropic": { ... }, "ollama": { ... } } }`: the host runs the profile `Llm:Profile` names, a chat picks from the
  same list, every profile in the one file; the `.env.{profile}` files go, a profile's key stays a secret
  (`Llm__Profiles__anthropic__ApiKey`).
- **2026-12-01, step 2b, how core's settings reach the host: "One record".** Introduce Parameter Object (Fowler):
  a record `CoreSettings` holds `AgentOptions` and `LlmSettings`, and the engine's limits from step 3, bound once by
  the builder and by `CoreSettingsBinding.From(configuration)` for a host built by hand; `AgentHost.Build` and the
  builder's context function take it as one argument, so later steps add a property, not a parameter.
- **2026-12-01, the secrets: "User secrets + vault".** Louis: "we must move secrets to appsettings secrets". Microsoft's
  pattern: a local run reads the Secret Manager's `secrets.json`, outside the repository, one `UserSecretsId` the host
  programs share (`dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" ...`); the containers get the same keys as
  environment variables, written by `settings.ps1` from the user secrets into a git-ignored compose env file; Azure's
  vault references are renamed to the new keys (`Llm--Profiles--anthropic--ApiKey`). Nothing is removed before what
  replaces it works: step 2c adds user secrets beside the .env loader (a test first proves the builder loads them in
  Development), step 8 adds the `UserSecretsId`, and step 9 lists every secret `.env.secrets` holds with its new key,
  writes the compose env file, sees Docker and Azure start on the new keys, and only then removes `HostEnvironment`
  and `config/.env.secrets`; Louis gets the list of keys to move once. How Azure reads the vault (its container apps'
  vault references as today, or the Key Vault configuration provider with a managed identity, a new package) goes to
  Louis on a card at step 9.
- **2026-12-01, step 3, the model's limits: "On each profile".** The retries and a provider's wait belong to the model
  profile, since they differ between providers and models: `Llm:Profiles:<name>:MaxRetries` (2) as since 2b, and a new
  `Llm:Profiles:<name>:Timeout` (10 minutes), read by a provider that honours one, Ollama today. They leave the
  engine's limits, which keep the turns', delegation's, the host's and web access's parts in the `Limits` section; a
  limit belongs to the part whose behaviour it constrains.
- **2026-12-01, step 4b, a limit a tool's description states: "Shown from the setting".** `AskAgent`'s "At most 3
  asks per turn, 5 minutes each" and `ReadAgentWork`'s "The latest 12,000 characters" are filled from
  `Limits:Delegation` (`AsksPerTurn`, `PeerTimeout`, `ReadAgentWorkCharacters`), and the runtime still enforces each.
  Accepted when: the defaults give byte-for-byte today's descriptions, so the golden files and the coding and triage
  recordings stay as they are; a limit changed changes its description; tests hold both. No other words of a
  description change.
- **2026-12-01, step 5b, how web access gets its limits: "One more argument".** `HostServices`' web delegate becomes
  `(AgentOptions, ReplayStore?, WebLimits) => IWebAccess`, `WebAccess.Create` takes the same three, and
  `agent.Web(WebAccess.Create)` stays as it is. Louis: "Pass WebLimits as one cohesive third argument. Don't pass five
  individual numbers, don't introduce another parts record, and make sure every configured limit reaches the
  component that owns it." The browser's page cap stays one gate for the whole process, now of the configured size,
  never an allowance per browser; the load and settle waits replace their fixed values.
- **2026-12-01, step 5b, the page size's unit: "Bytes, a size type".** `Limits:Web:PageBytes` stays in bytes, so a
  host can set 512 KB or 1.5 MB, and a small `ByteSize` writes it as the model reads it, in 1024-based units without
  misleading rounding: 5 MB, 1.5 MB, 512 KB, and bytes when no unit holds it to two decimals. The fetch tool's
  description and its too-large error both say the fetcher's own size; at 5 MB their words are today's.
- **2026-12-01, step 6, the API's settings: "Api, a part each".** One `Api` section whose parts are the records the
  code already reads, `Api:Door`, `Api:Sessions`, `Api:Admin` and `Api:SiteAddress`, and one parent `ApiSettings`;
  each consumer keeps asking for its own part. Louis: "Existing consumers keep their types", and the door fails shut,
  a bad session store stops the start, and the admin key falls back to the API's key, as today. A part becomes a
  bindable options type with its defaults, since the options pattern makes it with no arguments.
- **2026-12-01, step 6, the keys: "Each server its own".** Three credentials, each rotated without the others:
  `Api:ApiKey` and `Api:Auth` guard the API, `Mcp:ApiKey` and `Mcp:Auth` guard the MCP server over HTTP (stdio needs
  none), and `Agent:DefaultPeerApiKey`, renamed from `Agent:AgentApiKey`, is what a host sends a peer, with
  `Agent:PeerKeys`, renamed from `Agent:AgentPeerKeys`, first for a named peer. `Api:Auth` and `Mcp:Auth` are
  independent; `Api:Admin:Key` falls back to `Api:ApiKey`. Louis: "an application's incoming API credential, its
  incoming MCP credential, and its outgoing peer credential are three separate security boundaries."
- **2026-12-01, step 6, a bad value: "Stop at start".** A setting that can't be bound, or falls outside its range,
  stops the host as it starts and names its key, the door's cap too; the door never opens on a bad value. A cap of 0
  keeps its meaning, the door shut. Louis: "fail closed at runtime, fail fast at startup."
- **2026-12-01, step 6, where the chats' database is: "A sessions database type".** A `SessionDatabase` the API
  registers always, worked out from `Api:Sessions` when first asked: none for the memory store, the database for
  Mongo, and a Mongo store whose settings can't be read stops the start rather than falling back to memory. The
  budgets ask it instead of looking for an `IMongoDatabase` in the container. Louis: "Don't register IMongoDatabase
  with a factory that returns null."
- **2026-12-01, step 6c0, limits are required, never made where they're used: option 1, across the branch.** A
  limits type holds its defaults once, on its properties. A part that keeps to a limit takes the limits object as a
  required parameter and reads the value from it where it needs it; it never takes optional limits, never makes its
  own (`limits ?? new XLimits()`, `= new XLimits().Value`), and never copies a value into a field of its own. The
  host passes the bound object; a test builds the one it means. Louis: "Production code must never manufacture its
  own limits object or copy a limit into a separate scalar property", and "This is a framework-wide construction
  rule". Steps 3 to 6b had made 31 places optional with today's values as their fallback; step 6c0 makes every one
  required, the rule goes into `.claude/rules/csharp.md`, and `LimitsAreGivenTests` fails on the pattern anywhere
  in production code. Tests show a value other than the default reaching each part.
- **2026-12-01, step 6c0, the page size's second home: "A".** The 5 MB default lived twice, in `WebLimits` and as
  `IPageFetcher.DefaultLargestPageBytes` in the contracts, which the fetcher of a host with no web stated. Louis
  picked A of three: the no-web stand-in is given the host's `WebLimits` (Fowler's Special Case), `NoWebAccess` and
  `WebParts` take them, `NoWebAccess.Instance` goes, and the constant is removed, so the default lives only in
  `WebLimits`. Left out: B, the page size off the fetcher and read by the pack from its limits, a bigger change to
  what a pack is given; and C, the constant kept, which would state 5 MB with no web whatever the host set.
- **2026-12-01, step 6, the API's limits: "Api:Limits".** `ApiLimits` is a part of the API's section,
  `Api:Limits:*`, beside its door and its sessions; core's own stay in `Limits`. Louis: "Configuration should follow
  ownership", and a limit of the engine's that the API only uses stays in core's section. By the same rule an eval's
  turn is the evals library's, read with its settings.
- **2026-12-01, step 6, the browser and the API's limits: "In /v1/info".** The info reply carries the limits a
  client checks before it sends, in bytes, read from the same options the API enforces, and the web uses them; the
  API still checks every upload itself. Louis: "One contract, one source of truth, server-side enforcement."
- **2026-12-01, step 6, the browser's own read cap: "Keep 1 MB, fixed".** The chat in the browser keeps its 1 MB
  cap on reading an attached file, a guard of the browser's memory, not derived from the API's file size. Louis:
  "independent resource constraints get independent limits."
- **2026-12-01, step 6c2d, git's limits: "1, the runner class".** The static git runner becomes `GitRunner`, an
  instance that holds the API's limits (Fowler's Combine Functions into Class): it runs git within
  `Api:Limits:GitTimeout` and cuts a diff at `Api:Limits:DiffCharacters`, and the three git handlers are given it
  by their endpoints. Louis: "GitRunner can own the host's ApiLimits, keeping the diff cap and timeout together
  without repeating the limits argument across roughly 25 calls. It also matches the workspace handlers' pattern."
- **2026-12-01, step 6c3, the route the limits are read at: "GET /v1/limits".** There is no single `/v1/info`
  route, so the sizes a client checks get their own open info route, `LimitsReply(FileBytes, ChatFileBytes,
  UploadBytes)`, read from the same `ApiLimits` the API enforces; the web's upload card reads `UploadBytes` from it
  instead of its own 20 MB, and the setting is named `Api:Limits:UploadBytes` to match. Louis: "It gives the limits
  their own focused reply, keeps /v1/model about the model, and avoids turning /v1/info into a catch-all."
- **2026-12-01, step 6d2, the MCP transport: "Throwaway builder".** `Mcp:Transport` picks the host's builder, so it
  is read ahead through a `Host.CreateApplicationBuilder(args)` made only for that, with the same sources and order as
  the real builder, and parsed once by `McpTransportSetting`; `MCP_TRANSPORT` is dropped, no alias (ADR 0049), and
  the compose file passes its input on as `Mcp__Transport`. Louis: the read-ahead "should use the same configuration
  sources and precedence as the chosen builder", or it "could choose one host while the final configuration says
  another."
- **2026-12-01, step 6e, the data folder: "each part its own setting".** `Evals:DataFolder` is bound with
  `EvalsOptions` and `Site:DataFolder` with the CV store, each its part's own; every host that set
  `SITE_DATA_DIRECTORY` sets them to the same folder, so nothing moves, and the old name goes with no alias. Louis: the
  options pattern's separation of concerns says "settings for different parts of an app shouldn't depend on or be
  coupled to one another"; one folder in core's section is "wrong for core", and the evals reading a site's setting
  "breaks the framework and implementation split".
- **2026-12-01, step 6e, the evals' key: "the API's own key".** The evals send `Api:ApiKey`, read from the API's
  settings as they read its admin key, and always ask their own program at its loopback address: `Evals:ApiUrl` goes,
  since nothing sets it, and `EvalsOptions` loses its address and key. Louis: "the evals always ask their own program
  at its loopback address with its own key."
- **2026-12-01, step 7, how a pack declares its settings: "IPackOptions".** `IPackOptions` in Composition with
  `static abstract string Section`; `AddPack<TPack>()` finds the constructor parameters that are `IPackOptions` and
  binds each from its section through one generic `Bind<TOptions>()`, checked with the data annotations' attributes
  through `Validator.TryValidateObject`, naming the key, so packs reference only Composition and no new package.
- **2026-12-01, step 7, where the binding reads from: "the builder gets the configuration".** The catalogue is built
  as `AddLouisAgent` runs, before any container, so `AddLouisAgent` hands `builder.Configuration` to
  `LouisAgentBuilder`'s constructor (the parameterless test builder gets an empty one); each settings object is bound
  once and kept on the services, and packs read the configuration as it stands when `AddLouisAgent` runs. Louis:
  "the bound instance is registered on Services so nothing binds it twice."
- **2026-12-01, step 7, the coding demo's catalogue: "AddCoding".** `CodingCatalog` becomes `AddCoding(this
  LouisAgentBuilder agent)` in `LouisAgent.Coding.Catalog`, a Facade like `AddGuide()`: `AddPack<T>()` for every pack
  the demo lists and `AddIdentity<T>()` for the coding agent, the guide and the triage team, in today's order, so the
  builder binds every pack's options; the four coding programs call `.AddCoding()`, tests build the catalogue with
  `new LouisAgentBuilder(configuration).AddCoding().BuildCatalog()`, and the constructor scan leaves optional
  parameters at their defaults. Louis, of ADR 0137: "an agent ships as one package… one Add method".
- **2026-12-01, step 7d, the packs' own caps: "no pack cap becomes a setting".** This narrows the plan's scope for
  the packs. A cap is the tool's own working and stays a named constant inside it; one becomes a setting only when a
  host shows a need for it. A message that states a size takes a hole filled from that constant (the docs pack's
  "over 1 MB"), and a test holds that every number a tool's description states equals its constant.
- **2026-12-01, step 7e, the settings type's shape: "a self-typed interface".** From a review finding: `IPackOptions`
  asked nothing of the type, while binding needs a class with a parameterless constructor, so a third party's struct
  compiled and failed at start-up inside reflection. Louis: "IPackOptions<TSelf> where TSelf : class,
  IPackOptions<TSelf>, new(), with static abstract string Section; every options type declares itself
  (DocsOptions : IPackOptions<DocsOptions>)". `Bind<TOptions>` takes the same constraint; `IsSetting` holds a type
  that names itself, and one that names another type stops the catalogue build with a message naming the type and
  the rule, not `MakeGenericMethod`'s `ArgumentException`.
- **2026-12-01, step 8, the appsettings files: "golden files from the records, each program's composition a named
  method".** Louis: "each program's appsettings.json is a golden file rendered from the records' defaults ... Where it
  can, the sections come from what the builder binds"; and "each program's AddLouisAgent lambda becomes a named static
  Compose(LouisAgentBuilder agent) in its own project; Program.cs calls builder.AddLouisAgent(XComposition.Compose).
  The golden test creates the same kind of builder ... reads the BoundSection entries from builder.Services (no Build,
  no run)". `appsettings.Development.json` stays hand-written and holds only overrides; secrets are written empty and
  every secret's record reads blank as none, with a test that empty secrets still refuse a call without a key.
- **2026-12-01, the review of steps 1 to 8b, Louis's picks on its five choices.** C1: "a Duration type" beside
  `ByteSize` that writes a description's time truly ("20 seconds", "1 minute"). C2: "one test over all" tools whose
  descriptions take values, that no hole survives and no value goes unused. C3: one public `SettingText` in
  Composition for "a blank setting is none". C4: "the options way for every part": each host part binds its own
  section with a start-up check and a `BoundSection`, and the composition passes nothing. C5: the choices held as
  text in core's settings are "checked at start" through `SettingChoice.TryParse`, naming the key.
- **2026-12-01, step 8c, the model profiles in the files: "keys from the record, names and values from the file".**
  Louis: "The golden renderer treats Llm:Profiles as a map whose entries come from the committed appsettings.json, not
  from the composition. It keeps each profile name and each value the file holds. It writes every LlmOptions key in
  the record's order, filling any missing key with its default (secrets empty). An unknown key fails with the profile
  name and the key." The coding hosts list anthropic, ollama and ollama-triage, from today's `.env.{profile}` files;
  the site APIs only anthropic, since every listed profile is loaded at start; `Llm:Profile` names the one the host
  runs; Docker's and a local run's endpoints differ in `appsettings.Development.json`. "No agent.Profile(...), and no
  default profiles in core." The starter lists anthropic as the sites do, and the MCP server none, since its tool host
  loads no model.
- **2026-12-01, review B7, the old debt in the files the rename touches: "Fix them whole now".** Each file the
  retired names leave is fixed whole in the same commit: long comment lines wrapped, ids out, summaries under the
  cap, holes records for anonymous ones, nested conditionals flattened, regexes replaced where plain code does it.
- **2026-12-01, review B7, `ChatText`: "Two strings now, a row".** B7 changes only its two strings that named the
  old key; turning the shared chat's words into a `PartWords` dictionary factory, which would also give each word its
  key, is CL86 with the phase *Later*. `GettingStarted`'s words convert in step 8d, which rewrites that page's
  settings section.
- **2026-12-01, review B7, the prompts that named retired settings: "Re-record both now".** The web pack's skill and
  core's agents skill name the new keys, which changes the system prompt, so the coding and triage evals are run
  live again and their new recordings kept; the last runs cost about $0.014 and $0.028 before the judge. The site
  guide's eval reads the same skill, and is re-recorded too ("Yes, re-record it too").
- **2026-12-01, second review C-A, which hand-read environment variables become settings: "Only a host's own
  settings".** Rider's three (`RIDER_MCP_*`), the orchestrator's, `ACP_MOUNT_MAPPINGS` and the interpreters' paths
  (`PYTHON_PATH`, `PYTHON_VENV`, `POWERSHELL_PATH`, the bash paths) become options in their parts' sections.
  `OTEL_*`, `PATH`, `CONFIG_DIRECTORY` and EF's design-time factory stay as they are, each with a one-line comment
  saying why: read before configuration exists, or another tool's own contract. `AGENT_WORKING_DIRECTORY` stays a
  per-process value.
- **2026-12-01, second review B1, how a text setting reads blank as none: "In each setter".** Each text setting in
  core's and the evals' settings reads blank as none where it is set, one line each with C#'s `field` keyword, as the
  accounts' settings and the packs already do.
- **2026-12-01, second review B2, how a bound choice refuses a number: "A converter on each enum".** A
  `SettingChoiceConverter<TEnum>` in `LouisAgent.Choices` reads what the binder hands it through `SettingChoice`, and
  each choice enum a host binds names it, so the binder refuses a number or an unknown word and names the key.
- **2026-12-01, second review B6 and N6, the parts that read their section ahead.** Every part binds its section
  through `SettingsSection.Bind`, which records it, binds it, checks it at start and registers its value. Three read
  theirs while the host is composed, since what they register depends on it, and record the section the same way:
  the accounts (no database, no account service), the site's résumé store (its folder), and a pack's settings (the
  catalogue is built from them).
- **2026-12-01, C-A, where the interpreters live: "Agent:Scripts, exposed through IPackContext.Scripts".** One
  `ScriptInterpreters` type in Composition holds PythonPath, PythonVenv, PowerShellPath and BashPath (SKILL_SHELL
  dropped); core's `AgentOptions` binds it as `Agent:Scripts`, and the engine hands the same one to core's skills and,
  through a required `IPackContext.Scripts` with no default, to the shell pack, so a skill and a tool run the same
  Python and install into the same virtual environment.
- **2026-12-01, the coding eval's recording after C-A: "record once, before the PR".** A recording made now goes
  stale again at C1, so the evals whose replays are red are recorded live once, after the last change to what the
  model reads; until then each step reads why the replay fails, and stops if it is for any other reason.
- **2026-12-01, third review, the fetch timeout: "a web limit".** `WebLimits` gains `FetchTimeout`, 20 seconds by
  default, bounded as `PageLoadTimeout` is, read as `Limits:Web:FetchTimeout`; `PageFetcher` sets its client's wait
  from it, the robots fetcher with it. No tool description changes; the search providers' own 20 seconds are a
  finding of their own.
- **2026-12-01, third review, how the accounts' settings are checked: "Both: read early, check at start".** The
  accounts keep reading their section as the host is composed, which decides whether account services are
  registered, and also bind it through `SettingsSection.Bind` with `AccountsOptionsChecks`, so an unreadable SqlUrl,
  a provider with half its keys or a tenant name that isn't plain stops the start, naming the key.
- **2026-12-01, third review, what AttachmentCharacters bounds: "Everything kept".** The saved turn keeps the cut
  text through the same `AttachmentCut`, so the database never holds more of an attachment than a chat can use.
- **2026-12-01, C5, core's choices held as text: "1 — make them enums".** `WebReplay`, `LogContent`,
  `WebSearchProvider`, `PageRenderer` and `RatesFormat` are bound as enums through `SettingChoiceConverter`, so a
  word the enum hasn't, or a number, stops the start naming the key. `WebReplayMode` and a new `RatesFormat` sit in
  core's `Config/Choices`; `WebSearchProviderKind` and `PageRendererKind` in Composition's `Web/Choices`, beside the
  web contracts, with no implementation moved there. An alias is declared on its member, `[SettingAlias("ddg")]`,
  for the parser and the binder alike. The parsers the text needed, and their "unknown" messages, go.
- **2026-12-01, step 9, how a container gets its settings: "each program reads its own file", which replaces "A
  script for docker".** Each container program gets `appsettings.Docker.json` and `appsettings.Production.json` with
  what is fixed for its image (paths, time zone, culture, site address, the door, open identities), copied to its
  output and image. Compose sets `DOTNET_ENVIRONMENT=Docker` and `ASPNETCORE_ENVIRONMENT=Docker` on each service, the
  same value; Azure sets neither and runs Production. What compose takes from the shell at up time stays a compose
  env line under its new key: `Mcp__Transport`, the agent peers, and the model profile `LLM_PROFILE` picks (its new
  `Llm` key). The Azure yamls keep only `secretRef`s, renamed to the new keys, and the platform's own names
  (`OTEL_SERVICE_NAME`, `ASPNETCORE_FORWARDEDHEADERS_ENABLED`). `settings.ps1` only writes the git-ignored secrets
  env file from the user secrets. A test holds that every key in a compose environment block and a yaml env is one
  the program binds.
- **2026-12-01, step 9, the vault: "Vault references, renamed".** The container apps keep reading the vault
  `puls-keys` through their yamls' references, each secret renamed to its new key (`Llm--Profiles--anthropic--ApiKey`);
  no new package and no start-up dependency on the vault.
- **2026-12-02, step 9, the vault's names after all: "Keep today's names".** A container app's secret names take only
  lowercase letters, digits and dashes, `deploy.ps1` names each after its vault secret, and the two site apps hold
  different values for the same key, so renamed names would read `api--apikey--louis-agent`. The vault and the apps'
  secrets keep `anthropic-api-key`, `agent-api-key-louis-agent` and the rest; only each yaml env name becomes the
  setting's key (`Llm__Profiles__anthropic__ApiKey`), so the release after the merge needs no vault work first.
- **2026-12-02, step 9, where the deploy reads each app's secrets: "A store per site app".** The site API carries the
  user-secrets id `louis-agent-site` and the framework's API `louis-agent-framework`, so each holds its own
  `Api:ApiKey` and admin key; `deploy.ps1 secrets` reads the app's store, and the coding programs keep sharing
  `louis-agent`.
- **2026-12-02, step 9f, the usage probe's culture: "Print the line to add".** With no `.env`, the probe says the
  culture it found and prints the one line to put in a program's `appsettings.Development.json`; it writes no file,
  since the framework's tool knows no demo's programs.
- **2026-12-01, a console program started outside its folder: "Refuse, naming the folder".** A console host that
  finds no `appsettings.json` where it started stops at once with one line naming that folder and saying to start
  from the program's folder, rather than failing later on a missing key.
- **2026-12-01, the starter's secrets: "Its own id".** The starter API carries `louis-agent-starter`, so a site
  copied from it starts with a store of its own and never reads this repository's keys.

---
[Docs index](../README.md) · Related: [Plans](README.md) · [Work log](../work-log.md)
