# The design rules every change keeps

Loaded in every session, with `src/docs/CLAUDE.md`.

The design decisions every change keeps, one line each: the *why* is its ADR in [src/docs/adr/](../../src/docs/adr/README.md), the
*how* of the C#, Razor, CSS and docs rules loads with the file you edit, from `.claude/rules/`.

**The engine and its parts**

- **Reuse before building, and keep it simple** — reuse the repo's components and maintained packages (MIT, Apache,
  BSD); the simplest design that meets the step, nothing for a future no plan names. [ADR 0030](../../src/docs/adr/0030-build-or-adopt.md), [ADR 0055](../../src/docs/adr/0055-keep-it-simple.md).
- **A tool when it improves the prompt** — if a tool would make a prompt's job work better or more accurately, make the
  tool instead of another prompt rule; judgement stays in the prompt. [ADR 0080](../../src/docs/adr/0080-a-tool-when-it-improves-the-prompt.md).
- **Microsoft.Extensions.AI** — one `IChatClient` across providers; `FunctionInvokingChatClient` runs the tool loop; we
  sit at the Messages API tier with our own loop. [ADR 0002](../../src/docs/adr/0002-messages-api-tier-with-our-own-loop.md).
- **Framework and implementation are split, and this comes first** — `src/` is framework only, a demo holds its own
  config, docker, skills, deploy and tests; the solution tree is the disk; core ships no agent and every tool the model asks for is a pack. [ADR 0074](../../src/docs/adr/0074-the-folders-say-what-ships.md), [0076](../../src/docs/adr/0076-core-ships-no-agent.md).
- **Engine, identities and packs** — core names no product or country; an identity is who, a pack what it can do; a pack
  references no other pack, identity or eval; only a program's catalogue (`LouisAgent.Coding.Catalog`) knows them all. Weigh every reference against
  the engine split; a shared contract is a shared project or a tested duplicate. [ADR 0027](../../src/docs/adr/0027-engine-identities-and-packs.md), [0134](../../src/docs/adr/0134-an-eval-is-one-file-of-conversations.md).
- **Packs stay convertible to MCP** (`PackConvertibilityTests` holds the shapes) and **MCP exposes tools, not a
  model**: `LouisAgent.Mcp` hands an external client the raw tools; to have the agent do a whole task, call
  the API's sessions; a tool that needs a model takes Microsoft's `IChatClient`, never a provider of ours. [ADR 0028](../../src/docs/adr/0028-packs-stay-convertible-to-mcp.md), [AGENT_COMMUNICATION.md](../../src/docs/AGENT_COMMUNICATION.md).
- **Provider strategies** — where providers differ, one interface with an implementation per provider, picked in
  `LlmClientFactory`; never branch on the provider's name elsewhere. [ADR 0003](../../src/docs/adr/0003-provider-strategies.md).
- **Toolsets per session** — a session names its toolsets when it opens and keeps them; an engine per toolset list; a
  role's file may add its own, `?` only where the instance has it. [ADR 0006](../../src/docs/adr/0006-toolsets-per-session.md),
  [ADR 0025](../../src/docs/adr/0025-a-role-declares-its-toolsets.md).
- **An agent's subagents live inside it, a level-0 session is a mode, every agent loads the principles first** —
  prompts are embedded content, `agents/{identity}/` holding its voice, its skills and its subagents, a subagent named
  by its address everywhere, a prompt's level in its header; one mode file per product, `principles.md` opening every
  prompt. [ADR 0011](../../src/docs/adr/0011-prompts-are-content.md), [0133](../../src/docs/adr/0133-subagents-live-inside-their-agent.md), [0018](../../src/docs/adr/0018-built-in-prompts-embedded.md),
  [0019](../../src/docs/adr/0019-modes-one-file-per-product.md), [0020](../../src/docs/adr/0020-principles-for-every-agent.md).
- **Orchestration is an engine function** — agents as tools, typed results checked in code, one policy per turn
  tree; the orchestrator is an identity on core. [ADR 0031](../../src/docs/adr/0031-orchestration-is-an-engine-function.md).
- **A host composes through one builder** — `builder.AddLouisAgent(agent => …)` on .NET's `IHostApplicationBuilder`;
  a part of the host is bare, what goes into the catalogue takes `Add`; a pack's settings are the host's, an agent
  asks only by type; an agent ships as one package with one Add method; an engine is made only through
  `AgentEngine.CreateBuilder`, its parts one `AgentEngineParts`; the catalogue from one source. [ADR 0137](../../src/docs/adr/0137-a-host-composes-through-one-builder.md).

**Safety and measurement**

- **Arguments as data** (never through a shell) and **guard the context** (oversized results summarised, cut-off
  calls never run, failures carry their reason). [ADR 0004](../../src/docs/adr/0004-arguments-as-data.md), [0005](../../src/docs/adr/0005-guard-the-context.md).
- **History is append-only** — nothing edits the system prompt, tools or earlier messages mid-conversation; the
  finished streamed turn is appended whole, thinking blocks included. [ADR 0008](../../src/docs/adr/0008-history-is-append-only.md).
- **The browser says what it is, and takes a site's no** — Chrome's own user agent or an honest name, never a disguise;
  every fetch obeys `robots.txt` and the page's no-AI signals, in code; a page's own data (JSON-LD) is read in code
  before its text. [ADR 0038](../../src/docs/adr/0038-the-browser-says-what-it-is.md), [0068](../../src/docs/adr/0068-every-fetch-obeys-robots-txt.md), [0067](../../src/docs/adr/0067-a-pages-own-data-before-its-text.md).
- **A call waits for a person, bound to its answer** — the host's policy says run, ask, ask every time or refuse,
  and core enforces it; an approval reaches only its exact call, recording runs nothing, a set goes on whole; a visitor
  approves nothing;
  every host answers through the same engine operations; a typed command counts only in the operator's own chat. [ADR 0138](../../src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md).
- **A server is trusted by its pin and given a product's token** — a pin a person wrote (SHA-256 of the server's public
  key, one or more) is the only trust where set; the framework runs no OAuth, a product hands each marked server's token
  through `IServerTokens` on every request, https only, never kept; a 401 or 403 ends the call as not run, never sent
  again. [ADR 0146](../../src/docs/adr/0146-a-server-is-trusted-by-its-pin-and-given-a-products-token.md).
- **A typed draft is one record, checked whole** — what the model proposes to keep is its tool's one parameter,
  nested; each stage of its check hands back every problem as a `DraftProblem`, a later stage only once the earlier
  are clean; proved aside, kept only whole, decided on the version read. [ADR 0140](../../src/docs/adr/0140-a-typed-draft-is-one-record-checked-whole.md).
- **One process owns the skills** — the API alone opens the skills folder; every other host asks it over
  `/v1/skills` and runs only a snapshot of the version a hash names; no answer from the owner is a refusal; every
  child an agent starts runs as `Agent:Scripts:RunAs`, with no key in its environment. [ADR 0141](../../src/docs/adr/0141-one-process-owns-the-skills.md).
- **Measure every request, and show it** — the usage ledger is the only source of cost, priced by a dated table;
  unknown is `null`, never 0; every host shows the same totals. [ADR 0007](../../src/docs/adr/0007-measure-every-request.md).
- **The sites' Azure is one Bicep file a person deploys** — `src/site/deploy/azure/main.bicep` on Microsoft's
  verified modules, pinned, every name a parameter, the infrastructure and its rights but never the apps; proved by
  `what-if` against what runs, deployed with `deploy.ps1 infra` on a yes, never by CI. [ADR 0131](../../src/docs/adr/0131-the-sites-azure-is-one-bicep-file-a-person-deploys.md).
- **An eval is one file of conversations** — `{name}.eval.json` beside the identity it proves, facts in code,
  criteria a judge marks, a person's flip; a run is one file, recorded so its replay costs nothing; a pack or
  an identity references no eval project, a live run waits for Louis's go, and a public page shows only a run
  published with its site and passed by the check. [ADR 0134](../../src/docs/adr/0134-an-eval-is-one-file-of-conversations.md).
- **Nothing is backward compatible until something is sold** — no migration, alias, lenient reader or second parser
  for what we store or send between our own parts. [ADR 0049](../../src/docs/adr/0049-nothing-is-compatible-before-a-sale.md).

**The code** (the how in `.claude/rules/csharp.md` and `csharp-summaries.md`)

- **No message text inline in C#**, and stdout is a protocol: logs go through `ILogger` to stderr; **no anonymous
  types or `dynamic`**: a message's holes are a record, an object built for a call a named local first. [ADR 0009](../../src/docs/adr/0009-message-text-as-enum-templates.md), [0119](../../src/docs/adr/0119-declare-name-then-pass.md).
- **A name says what the thing is, in plain words** (Louis, 2026-11-16, of `lede`: "what does that mean? names
  must be meaningful"): a class, a parameter, a CSS class or a file is named so a reader knows it without looking
  anything up; no trade jargon (`lede` is `summary`, `kicker` is `topic`).
- **A name says what it is, or what it does, by its kind**: a method a verb, `Async` on what is awaited or streamed,
  a stream operator an extension named for what it gives back (`turn.Paced(clock)`), a factory `Of`, `From`, `For`,
  `Create` or `Parse` by what it is made from, `Try…` a Boolean, an event's answer `On…`; a type a noun with no empty
  word (`Info`, `Data`, `Base`), with .NET's endings and ours (`…Holes`, `…Reply`); touched files fixed. [ADR 0126](../../src/docs/adr/0126-a-name-says-what-it-is-by-its-kind.md).
- **A project is named for its namespace**: folder, project file, DLL and package carry its `RootNamespace` in
  PascalCase (`LouisAgent.Packs.Web`), its tests `.Tests` or `.IntegrationTests`. [ADR 0129](../../src/docs/adr/0129-a-project-is-named-for-its-namespace.md).
- **The framework ships as packages, one tag each**: a project is a package only by saying `IsPackable`; a merge to
  `main` that changes a package releases it and what is built on it, tagged `LouisAgent.Core-0.2.0` after the push
  (a hand tag on a commit of `main` still works, none is released from another), published with a guard; a package
  carries all a product needs outside this repository (its Sass, its run-time files), proved from outside. [ADR 0130](../../src/docs/adr/0130-the-framework-is-published-as-packages-one-tag-each.md).
- **A host's settings are options, appsettings their defaults** — every setting a key of its section, bound once by
  `SettingsSection.Bind` and checked at start, naming the key; a program's `appsettings.json` names each at its default,
  an environment's file only what that place changes, a secret never in the repository. [ADR 0139](../../src/docs/adr/0139-a-hosts-settings-are-options-appsettings-their-defaults.md).
- **Choices are enums, not strings**, parsed once with `SettingChoice.TryParse`, written with `.Wire()`; a repeated
  name is an enum too; a setting that decides whether data is kept fails loud, one that opens access fails shut. [ADR 0024](../../src/docs/adr/0024-choices-are-enums.md), [ADR 0043](../../src/docs/adr/0043-repeated-names-are-enums.md).
- **Records for values, classes for things; JSON and MongoDB through records**, never an anonymous object, a static
  `Of` to build one from another; **required for existence, optional for configuration**: the constructor takes what
  a type can't be without, an option is an init property with a default; **dates are UTC**. [ADR 0040](../../src/docs/adr/0040-records-for-values-classes-for-things.md),
  [0041](../../src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md), [0048](../../src/docs/adr/0048-mongo-through-records.md),
  [0046](../../src/docs/adr/0046-dates-are-utc.md).
- **Separate by concern**: 200 lines of code per file (tests 400), one concern per folder, namespace = folder path,
  dependencies one way. [ADR 0010](../../src/docs/adr/0010-folders-by-concern.md), [0034](../../src/docs/adr/0034-code-a-person-can-maintain.md),
  [0044](../../src/docs/adr/0044-the-size-limit-counts-code.md).
- **Every class and method has a summary**, written like a person, two sentences at most, with its pattern and its
  ADRs and never how it works inside; a step inside a method gets one plain line.
  [ADR 0050](../../src/docs/adr/0050-summaries-like-a-person.md).
- **Ask the type**: what is known about a thing (a sum, a measure, a format, a check) lives on a named type for
  it, and code calls it, never working it out where it stands; a number with a meaning has a name.
  [ADR 0123](../../src/docs/adr/0123-ask-the-type.md).
- **No nested conditionals, and an endpoint is a named method** returning `TypedResults`.
  [ADR 0051](../../src/docs/adr/0051-flat-conditionals-and-named-endpoints.md), [ADR 0045](../../src/docs/adr/0045-typed-answers-and-a-shared-contract.md).
- **Edit, never a script; layout only through the formatter; a rename through Rider; Rider's tools first.**
  [ADR 0052](../../src/docs/adr/0052-edit-never-script.md).
- **Each craft builds its own files** — another craft reviews them, read-only; no agent commits or pushes; a guard holds
  each builder to its paths, and only the software engineer changes a guard, with a boundary review each time; the main session never writes the work. [ADR 0145](../../src/docs/adr/0145-each-craft-builds-its-own-files.md).
- **Test first**: every case where safety, sign-in, keys, private photos or money hang on it, a few everywhere else
  ([how many](tests.md#what-every-test-is)). Tests are platform-neutral (they run on Linux in the agent's containers).
  [ADR 0014](../../src/docs/adr/0014-test-first.md). **Test what you touch** while coding; the full suite once, when the feature is built. [ADR 0075](../../src/docs/adr/0075-test-what-you-touch.md).

**The web and the docs** (the how in `.claude/rules/razor.md` and `docs.md`)

- **Every site is built on the framework's web:** what would be the same on every site is in `LouisAgent.Web`, which names no
  site; a site holds only its words, brand, colours, addresses, own pages and which packs and views it uses, and names its areas with `AddSiteAreas`, **nothing wired by hand from the framework**; every
  place on a page has its own address, `/proof/rand`, never a `#`. [ADR 0084](../../src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md), [0107](../../src/docs/adr/0107-every-section-has-an-address.md), [0120](../../src/docs/adr/0120-nothing-is-hand-wired-from-the-framework.md).
- **Layout is Bootstrap's, in the whole solution** (Louis, 2026-11-17: "bootstrap is a universal rule for this
  project"): the grid, columns, breakpoints, spacing, display, sticky and offcanvas are Bootstrap 5.3's classes in a
  component's markup; our Sass never writes a grid or a breakpoint, only what Bootstrap doesn't do.
  [ADR 0085](../../src/docs/adr/0085-styles-are-written-in-sass.md).
- **A site's look is a theme and a style, and a theme is values:** the page's `<html>` says both; a theme is a
  package that sets every name the framework lists, for light and dark, and holds no rule for a component; a
  component reads names and never names a theme; the visitor picks and the browser remembers.
  [ADR 0124](../../src/docs/adr/0124-a-sites-look-is-a-theme-and-a-style.md).
- **One site's feature stays in that site, and a part any site could draw goes to the framework.** Louis,
  2026-11-13, of the CV's records placed in the framework's web: "this is not a framework feature", "this belongs
  to .site only". And the same day, of the showroom's parts: "things that can be shared, must go to framework",
  "like cool components we could reuse later in other projects". So ask whose it is. A page, its content and
  its data are one site's, and go in that site's project with their tests. A part that knows nothing of the
  site, such as a deck of cards or a framed window, goes in `LouisAgent.Web`. Not clear which: ask Louis.
- **Every page is configured framework components**: no page or view, a site's, a framework area's or a pack's,
  holds HTML, only `LouisAgent.Web`'s controls given its words and data; a raw element lives only inside a control,
  which the theme styles; a shape any page repeats is one control built in the framework first; a site's one-off look
  is its class on a framework control, styled in a global partial, and its drawing a file drawn by `MarkImage`.
  [ADR 0125](../../src/docs/adr/0125-a-site-is-configured-framework-components.md).
- **Words come from a dictionary factory**: a page's words are never a list of string literals in C#, but
  `PartWords<TPart, TValue>` (`LouisAgent.Web`), keyed by an enum of its parts, a test holding that every key
  has its words; a page converts when touched. [ADR 0132](../../src/docs/adr/0132-words-come-from-a-dictionary-factory.md).
- **A `.razor` holds markup only**, a page over about a hundred lines splits, **the web shows the live results**.
  [ADR 0034](../../src/docs/adr/0034-code-a-person-can-maintain.md), [ADR 0042](../../src/docs/adr/0042-the-web-shows-the-live-results.md).
- **A doc is true, and it teaches**: every statement is checked against the code and nothing is invented (unsure while
  writing: read the code first); it explains in detail, in the order a reader needs: what it is for, the main path as
  a story, the why of each part, a name of code after its idea. **No build history in a doc**: who picked what and how the work went stay in git. **One type per doc**; a done plan is deleted. [ADR 0013](../../src/docs/adr/0013-documentation-structure.md).
