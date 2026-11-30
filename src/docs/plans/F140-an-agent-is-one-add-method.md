# F140.3: an agent is one Add method

![An agent is one package a host adds with one Add method: the host names each agent once and gives the packs that take settings, and each agent's package adds its identity and asks for its packs by type](diagrams/F140-an-agent-is-one-add-method-overview.svg)

> **Plan, approved by Louis on 2026-11-30** ("finish F140.3 unattended"). This is the third and last child of
> [F140](F140-one-builder.md), the builder.

## Context

**What Louis asked.** On 2026-11-29 he sent Justin Schroeder's talk "Why Domain-specific Agents Are the Future" and
said "like this". After his first picks he set the aim: "this must be the goal for our agents, we have to make it
easy for devs to work with, to add an agent and to configure a host", and "we have to make everything in this
builder pattern". F140.1 built the builder and F140.2 put every web host on it, so a host names its parts once. What
is left is the agent: today a host still writes its catalogue by hand, knowing every identity and every pack each one
needs. louis-agent.dev's `SiteCatalog` news up four identities and three packs, and the framework site's
`FrameworkCatalog` one identity and two packs.

**What it means.** The talk's point is that the thing you hand someone should be a whole small agent, its own prompt,
tools and context: "a Gmail agent beats a Gmail skill". The framework has the parts. An identity is who the agent is,
a pack what it can do (ADR 0027). What is missing is the handing over: an agent isn't one thing a host can install.

**What was read.**
- The code: `LouisAgentBuilder` (`AddPack(IAgentPack)`, `AddPack<T>()`, `AddIdentity<T>()`), whose `CatalogEntries`
  already holds F140.1's rules: the host's instance of a pack wins, a type asked for twice is one pack, two instances
  of one type stop start-up. `SiteCatalog`, `FrameworkCatalog` and the identities they name: `GuideIdentity` (packs
  docs, leads, site), `RestaurantIdentity`, `LawPracticeIdentity` and `GuesthouseIdentity` on their shared
  `ShowroomIdentity` (leads, site), and `FrameworkIdentity` (docs, site). Each identity names its packs by their wire
  names in `IAgentIdentity.Packs`.
- The rules that reach it: an identity project references only `LouisAgent.Composition`
  (`ArchitectureTests.ADemosIdentity_ReferencesOnlyTheContracts`, ADR 0027); a project is named for its namespace
  (ADR 0129); a package says `IsPackable` and is in `PackagesTests`' list, and `ConsumerBuildsAnAgentTests` packs
  them all for a project outside the repo (ADR 0130); `BuilderNamesTests` holds that what adds to the catalogue is
  named `Add…`.
- Outside the repo, read on 2026-11-29 for the draft: the Standard Agent Specification 0.2.0, where an agent is a
  package that does nothing until a host composes it; Microsoft's guidance to "use a single `Add{GROUP NAME}`
  extension method to register all of the services required by a framework feature"; and its options guidance for
  library authors, where the library registers and the consumer configures.

## Louis's picks

**2026-11-29, for the draft.**
- **A host adds a whole agent with one Add method**, such as `agent.AddGuide()`, over a plugin contract a package's
  class implements and over a host that scans for agents.
- **An agent's packs stay separate packages that its package depends on**, and its Add method adds each, over packs
  inside the agent's package (it would end a pack taken or served over MCP alone, ADR 0028) and over packs by name.
- **A pack's settings belong to the host, never to an agent.** An agent asks for a pack by type with no settings; a
  host adds an instance of a pack that takes settings, built with its own (F140.1 built this).

**2026-11-30, for this plan.**
- **An agent package per agent**, such as `LouisAgent.Agents.Guide`, referencing the identity, the agent's packs and
  core's builder, and holding only its Add method, over the Add method in the identity project (it would break ADR
  0027's rule that an identity references only the contracts) and over one in the host's catalogue (no one outside
  could install it).
- **The Add method takes its own package's namespace**, `LouisAgent.Agents.Guide`: "The namespace should tell the
  developer where the capability comes from", and "Don't make an exception to ADR 0010 for convenience when the
  existing builder API already has a clear convention".
- **The eval definition travels; a recorded run doesn't**: "definition travels with the agent; evidence travels with
  the host or its tests", over shipping the first repeats and over a recordings package per agent.
- **The two sites' agents move**: the guide, the showroom's three businesses and the framework Orbi, so real agents
  show a pack asked for twice held once, with a sample agent for the proof from outside the repo. The coding agent
  and the triage team follow later. The showroom's three keep their shared identity library: "Each Add method should
  register only its own business identity, while reusing the existing shared identity library."

## Design

### What a program becomes

louis-agent.dev's program gives the packs that take settings, then adds each agent with one line:

```csharp
builder.AddLouisAgent(agent =>
{
    var resumes = ResumeStore.FromEnvironment();
    agent.Anthropic().Web().Telemetry()
        .Api().Evals().Budgets()
        .Pages(app => app.MapMovedPages())
        .Site<LouisAgent.Site.App>(services => SitePageServices.Register(services, resumes),
            home: LouisAgent.Site.LouisAgentDevAreas.Home)
        .Routes(v1 => v1.MapSiteResume(resumes))
        // The packs that take settings, as instances the host builds with its own.
        .AddPack(new DocsPack(DocsOptions.FromEnvironment()))
        .AddPack(new LeadsPack(LeadsOptions.FromEnvironment()))
        .AddGuide()
        .AddWheatfieldKitchen().AddKoringlandAttorneys().AddSeemeeuGuesthouse();
});
```

And inside the guide's package sits the one method that knows what the guide needs:

```csharp
namespace LouisAgent.Agents.Guide;

public static class GuideAgent
{
    public static LouisAgentBuilder AddGuide(this LouisAgentBuilder agent) => agent
        .AddPack<DocsPack>()
        .AddPack<LeadsPack>()
        .AddPack<SitePack>()
        .AddIdentity<GuideIdentity>();
}
```

The method passes no settings. `AddPack<DocsPack>()` is resolved to the host's instance; `SitePack` takes none, so it
is built once. If a host forgets the docs pack's instance, start-up stops and names the pack and the settings it needs,
as F140.1's rule says. The showroom's three Add methods sit in one package, `LouisAgent.Agents.Showroom`, since the
three businesses share one identity library, and each adds only its own business. The framework Orbi's is
`AddFrameworkOrbi()`.

An identity names its packs as strings; its Add method adds them by type. The two must agree, so each agent's test
holds that its Add method asks for exactly the packs its identity names, and nothing else.

### The pictures

![The interface design](diagrams/F140-an-agent-is-one-add-method-interface-design.svg)

![The architecture](diagrams/F140-an-agent-is-one-add-method-architecture.svg)

![Communication: louis-agent.dev names its agents](diagrams/F140-an-agent-is-one-add-method-communication.svg)

![Objects: louis-agent.dev's catalogue in memory](diagrams/F140-an-agent-is-one-add-method-objects.svg)

### Namespace map

| Type | Folder | Namespace | Step |
|---|---|---|---|
| `SampleAgents` (`AddSampleAgent()`, `AddSecondSampleAgent()`), `SampleIdentity`, `SamplePack` | `src/tests/packages/LouisAgent.Agents.Sample/` | `LouisAgent.Agents.Sample` | 1 |
| `AgentPackageTests` | `src/tests/engine/LouisAgent.Core.Tests/Hosting/Builder/` | `LouisAgent.Core.Tests.Hosting.Builder` | 1 |
| `ConsumerBuildsAnAgentTests` (an agent installed from outside) | `src/tests/packages/LouisAgent.Packages.IntegrationTests/` | `LouisAgent.Packages.IntegrationTests` | 2 |
| `FrameworkAgent` (`AddFrameworkOrbi()`) | `src/site/LouisAgent.Agents.Framework/` | `LouisAgent.Agents.Framework` | 3 |
| `GuideAgent` (`AddGuide()`) | `src/site/LouisAgent.Agents.Guide/` | `LouisAgent.Agents.Guide` | 4 |
| `ShowroomAgents` (`AddWheatfieldKitchen()`, `AddKoringlandAttorneys()`, `AddSeemeeuGuesthouse()`) | `src/site/LouisAgent.Agents.Showroom/` | `LouisAgent.Agents.Showroom` | 5 |
| each agent's tests (its packs match its identity's) | `src/tests/site/` beside the site's tests | as their folders | 3 to 5 |
| `SiteCatalog`, `FrameworkCatalog` | gone | — | 6, 3 |

### Folder trees

```
src/site/                                   src/site/
├── LouisAgent.Identities.Framework         ├── LouisAgent.Agents.Framework      (new, step 3)
├── LouisAgent.Identities.Guide             ├── LouisAgent.Agents.Guide          (new, step 4)
├── LouisAgent.Identities.Showroom          ├── LouisAgent.Agents.Showroom       (new, step 5)
├── LouisAgent.SiteApi (SiteCatalog)        ├── LouisAgent.Identities.Framework  (unchanged)
└── LouisAgent.SiteFrameworkApi             ├── LouisAgent.Identities.Guide      (unchanged)
    (FrameworkCatalog)                      ├── LouisAgent.Identities.Showroom   (unchanged)
                                            ├── LouisAgent.SiteApi               (no catalogue)
                                            └── LouisAgent.SiteFrameworkApi      (no catalogue)
src/tests/packages/
└── LouisAgent.Agents.Sample                (new, step 1: a test-only package)
```

### What is reused

The builder's `AddPack`, `AddPack<T>()` and `AddIdentity<T>()` and their catalogue rules, from F140.1, unchanged. The
identities and the packs, unchanged. The packages' proof from outside the repo, `ConsumerBuildsAnAgentTests`, which
already packs every package into a folder and builds an outside project from it. No new package from outside.

The site's three agent packages aren't published (ADR 0130): they are louis-agent.dev's and the framework site's, and
nothing outside builds on them. The sample agent is a test-only package, packed by the outside test as
`LouisAgent.Testing` is. The agent packages get no design doc of their own; the site's and the identities' docs say
what each holds.

## Steps

Each is one commit with its test written first and seen failing, then a stop.

1. **A sample agent package with its Add methods**, in `src/tests/packages/LouisAgent.Agents.Sample`: a sample
   identity, one pack of its own, and two Add methods that both ask for the framework's calculator pack. The test, in
   core's tests, builds a host with only `AddSampleAgent()` and asks the agent a question on a fake model; a second
   test adds both agents and counts the calculator pack once.
2. **The proof from outside the repository.** `ConsumerBuildsAnAgentTests` packs the sample with the framework's
   packages, and a project outside the repo installs it and adds it with one line; its agent answers with its own
   pack, and the second sample agent loads beside it with the shared pack held once. `PackagesTests` and the count
   say 27.
3. **The framework Orbi's package.** `LouisAgent.Agents.Framework` with `AddFrameworkOrbi()`; its test holds that the
   method asks for exactly the packs `FrameworkIdentity` names. The framework site's program adds the docs pack's
   instance and calls it, and `FrameworkCatalog` goes; the tests that read the program follow.
4. **The guide's package.** `LouisAgent.Agents.Guide` with `AddGuide()`, its test as in step 3.
5. **The showroom's package.** `LouisAgent.Agents.Showroom` with its three methods, each adding only its business's
   identity from the shared library, its test as in step 3 for each.
6. **louis-agent.dev's program adds its agents.** The docs and leads packs' instances, then the four Add methods;
   `SiteCatalog` goes. A test builds the site's catalogue as the program does and holds four identities and three
   packs, each held once, the docs and leads packs the host's instances.
7. **The guide for developers.** A how-to in `src/docs/guides/`, "Ship an agent as a package": the agent package,
   its Add method in its own namespace, its packs as dependencies asked for by type, the host's instances for packs
   with settings, the eval file that travels and the run that doesn't.
8. **F140 finishes.** The docs and pictures of every project touched, the records, the write-up, and F140 closed: its
   lasting parts into ADR 0137 and the design docs, its two plans and their pictures deleted.

## Verification

Each step runs the tests of what it touched; the full suite of unit tests runs before the pull request, with `main`
merged in. No golden file may change: nothing the model reads moves. By hand: both site containers rebuilt from the
branch, the guide and a showroom business answer a first message, and the framework Orbi answers on its site; each is a
small paid call on the sites' model, reported with its cost. The outside proof runs in CI's integration tests.

**Done when:** a project outside the repository installs one agent package and adds it with one line, and the agent
answers with its own packs; a second agent that shares a pack loads beside it with the pack held once; and
louis-agent.dev's and the framework site's programs add their agents with one Add method each and write no catalogue.

## Concepts

The composition root again, Mark Seemann's name for the one place a program says what it is made of: after F140.3 it
is one line per agent. An agent package is a **facade** over an identity and its packs, the one method that knows what
the agent needs. It sits under skill 20, Extensibility, in [GOAL.md](../GOAL.md), and serves skill 10, Multi-agent
orchestration, since an agent that is easy to install is easy to ask.

## Approved during the build

**2026-11-30, step 1: the sample's real calculator pack and the site boundary.** `SiteBoundaryTests` read every
project under `src/` but the site's, so the sample in `src/tests/packages/` asking for the calculator pack would fail
`OnlyTheSite_ReferencesAPackOrAnIdentity`. Louis's pick: option 1, with the scopes split. "Keep all non-site test
projects in the check that ensures nothing else references the framework's site. Exclude all test projects under
src/tests/ only from the check that restricts shipped framework projects from referencing packs and identities.
Follow the existing test-project exclusion pattern in AFrameworkProject_ReferencesNoDemoOrPack. Keep the sample
agent's real Calculator pack dependency and prove it through the outside-package test. Update the test descriptions
to make the different scopes explicit." And: "the outside consumer must actually restore the sample agent and its
Calculator dependency from the temporary NuGet feed. Merely seeing a ProjectReference in the sample project isn't
sufficient proof."

## Sources

- [Standard Agent Specification 0.2.0](https://standardagentspec.org), its packaging page
- [Microsoft, register groups of services with extension methods](https://learn.microsoft.com/aspnet/core/fundamentals/dependency-injection)
- [Microsoft, options pattern guidance for library authors](https://learn.microsoft.com/dotnet/core/extensions/options-library-authors)
- [Fowler, Plugin](https://martinfowler.com/eaaCatalog/plugin.html)
- [The talk, as the conference wrote it up](https://ai.engineer/talks/the-future-is-domain-specific-agents)

---
[Plans](README.md) · [F140's plan](F140-one-builder.md) · [TODO](../../../TODO.md)
