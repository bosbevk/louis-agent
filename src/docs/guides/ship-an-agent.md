# Ship an agent as a package

> **How-to.** Turn an identity and the packs it uses into one package a host adds with one line, as
> `builder.AddLouisAgent(agent => agent.AddGuide())`. **Elsewhere:** the builder and its rules in
> [ADR 0137](../adr/0137-a-host-composes-through-one-builder.md); making the identity in
> [Build an identity](build-an-identity.md), a pack in [Build a pack](build-a-pack.md); releasing a package in
> [Publish the framework](publish-the-framework.md).

![Ship an agent as a package: the host gives the packs that take settings and adds each agent with one line; the agent's Add method asks for its packs by type and adds its identity; its eval travels with it](diagrams/ship-an-agent.svg)

An agent is who it is and what it can do: an identity, and the packs it names. Without a package of its own, every
host that runs it has to know both, and write them into its catalogue by hand. An **agent package** puts that
knowledge in one place, one extension method on the builder, so a host says `.AddGuide()` and gets the guide with
everything it needs. The method is a facade: the host sees one call, and the package keeps the list.

The repo's agents are shipped this way. louis-agent.dev's host adds the guide and the showroom's three businesses
from `src/site/LouisAgent.Agents.Guide` and `src/site/LouisAgent.Agents.Showroom`, and the framework's site adds the
framework Orbi from `src/site/LouisAgent.Agents.Framework`. The smallest one is the sample in
`src/tests/packages/LouisAgent.Agents.Sample`: two agents, one pack of their own, and the framework's calculator,
which both ask for. Read it beside this guide.

![Shipping an agent: the package, its Add method asking for packs by type, its test, the host's instance for a pack that takes settings, the one line in the host, and the package installed outside](diagrams/ship-an-agent-flow.svg)

## 1. Make the agent's package

Make a class library named for the agent, `LouisAgent.Agents.{Agent}`, so the project, its namespace and its package
are one name (ADR 0129). It references three things: `LouisAgent.Core`, for the builder; the identity's project; and
each pack the identity names. The packs stay packages of their own, so someone can take a pack without the agent,
or serve it over MCP alone (ADR 0028).

```xml
<ItemGroup>
  <ProjectReference Include="..\..\engine\LouisAgent.Core\LouisAgent.Core.csproj" />
  <ProjectReference Include="..\LouisAgent.Identities.Guide\LouisAgent.Identities.Guide.csproj" />
  <ProjectReference Include="..\..\..\packs\tools\LouisAgent.Packs.Docs\LouisAgent.Packs.Docs.csproj" />
  <ProjectReference Include="..\..\..\packs\tools\LouisAgent.Packs.Leads\LouisAgent.Packs.Leads.csproj" />
  <ProjectReference Include="..\..\..\packs\tools\LouisAgent.Packs.Site\LouisAgent.Packs.Site.csproj" />
</ItemGroup>
```

The identity keeps its own project, referencing only `LouisAgent.Composition`. The agent package sits on top of it,
so the identity never learns about the engine.

## 2. Write its Add method

One static class, in the package's own namespace, with one extension method per agent. The namespace tells a reader
where the agent comes from: a host writes `using LouisAgent.Agents.Guide;` and finds `AddGuide()`. The method asks
for each pack the identity names by its type, and adds the identity:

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

Name it `Add` and the agent, since it adds to the catalogue; a part of the host that isn't the catalogue takes a
bare name. `BuilderNamesTests` holds that. A package may hold several agents that share an identity library, as the
showroom's does, each method adding only its own identity.

## 3. Leave a pack's settings to the host

The Add method passes no settings. A pack asked for by type is built once, however many agents ask for it, so the
guide and the three businesses all asking for the site pack hold one. A pack that takes settings, such as the docs
pack's `DocsOptions`, belongs to the host: the host builds its instance with its own settings and adds it, and that
instance wins over every `AddPack<DocsPack>()`. A host that forgets it stops at start-up, before anything runs:

```text
The pack 'DocsPack' takes settings, and the host never added it with them.
The host adds it as AddPack(new DocsPack(…)).
```

## 4. Hold it with a test

An identity names its packs as text, and its Add method asks for them by type, so the two can drift. A test holds
them together: build a catalogue with the host's instances and the Add method, and check its packs are exactly the
ones the identity names. From `GuideAgentTests`:

```csharp
var docs = new DocsPack(new DocsOptions { Root = "test-docs" });
var leads = new LeadsPack(new LeadsOptions { To = "a@example.test" });
var catalog = new LouisAgentBuilder().AddPack(docs).AddPack(leads).AddGuide().BuildCatalog();

Assert.That(catalog.Packs.Select(pack => pack.Name), Is.EquivalentTo(new GuideIdentity().Packs));
```

Add a test that start-up stops without a pack's instance, and, when two agents share a pack, one that it is held
once, as `ShowroomAgentsTests` does.

## 5. Add it to a host

The host's program gives the packs that take settings, then adds each agent with one line. From louis-agent.dev's:

```csharp
builder.AddLouisAgent(agent =>
{
    agent.Anthropic().Web().Telemetry()
        .Api().Evals().Budgets()
        .AddPack(new DocsPack(DocsOptions.FromEnvironment()))
        .AddPack(new LeadsPack(LeadsOptions.FromEnvironment()))
        .AddGuide()
        .AddWheatfieldKitchen().AddKoringlandAttorneys().AddSeemeeuGuesthouse();
});
```

The first agent added is the default, the one a session with no role runs as. `AddLouisAgent` loads the `.env` files
before it calls the lambda, so `FromEnvironment()` there reads them.

## 6. Ship it outside the repository

An agent package can be packed like the framework's: say `<IsPackable>true</IsPackable>` and add it to
`PackagesTests`' list. Its project references become package dependencies, so a project outside the repository
installs the agent and gets its packs with it. `ConsumerBuildsAnAgentTests.AProjectOutside_InstallsAnAgent_AndAddsItWithOneLine`
proves it with the sample: a program outside the repo restores `LouisAgent.Agents.Sample` and the calculator from a
local feed, adds both sample agents with one line each, and the first answers with its own pack's tool. Releasing a
package is [Publish the framework](publish-the-framework.md); the site's agent packages aren't packed, since only
the sites use them.

## 7. Let the eval travel, and keep the runs

An agent's eval file is part of the agent, so it travels with it: `{name}.eval.json` sits beside the identity's voice
and is embedded with it (`<EmbeddedResource Include="agents\**\*.eval.json" />`), and the host reads it at start-up
when it names `.Evals()` (ADR 0134). A recorded run is evidence about one host, so it stays with that host: the
guide's are in `src/site/recordings/evals/guide/`, where its replay test reads them. Running and recording an eval is
[Run an eval](run-an-eval.md).

## Check it

- The Add method asks for exactly the packs the identity names, and the test says so.
- No Add method passes settings; each pack that takes them is the host's instance, and start-up stops without it.
- The host's program adds the agent with one line and writes no catalogue of its own.
- The agent's package references the identity and its packs; the identity references only the contracts.

---
[Guides](README.md) · [Docs index](../README.md) · Related: [Build an identity](build-an-identity.md) · [Build a pack](build-a-pack.md)
