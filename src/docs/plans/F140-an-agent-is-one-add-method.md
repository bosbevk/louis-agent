# Draft: an agent is one Add method, a child of F140

![An agent is one package a host adds with one Add method: the host names the agent once, and the Add method brings its identity, its packs and its eval file](diagrams/F140-an-agent-is-one-add-method-overview.svg)

> **Plan draft, not yet approved** (2026-11-29). This is what one child of F140, the builder, will hold. A child's
> plan is written when the child starts, and F140 has no plan yet, so this page keeps Louis's picks and the research
> until then. It has only its overview picture: the interface picture is drawn from real signatures, and the
> builder's don't exist yet. When F140 is planned, this page becomes that child's plan or is folded into the
> parent's.

## Context

**What Louis asked.** On 2026-11-29 he sent Justin Schroeder's talk "Why Domain-specific Agents Are the Future" and
said "like this". After the picks below he set the aim: "this must be the goal for our agents, we have to make it
easy for devs to work with, to add an agent and to configure a host", and "we have to make everything in this
builder pattern". He placed the builder "after f7".

**What it means.** The talk's point is that the thing you hand to someone else should be a whole small agent, with
its own prompt, tools and context. Its line for it is "a Gmail agent beats a Gmail skill". In this framework the
parts are there already. An identity is who the agent is, a pack is what it can do, and a subagent is asked by its
address (ADR 0027, 0133, 0117). What is missing is the handing over. Our packs are NuGet packages (ADR 0130), but
an agent is not one thing a host can install.

**What a host does today.** It writes its catalogue by hand, and so it has to know every identity and every pack
that identity needs. The coding demo does it in `demos/louis-agent/hosts/LouisAgent.Coding.Catalog/CodingCatalog.cs`,
which news up nine packs and three identities. Puls does the same in its own repository, with an enum and a switch
per pack.

**What was read.** The Standard Agent Specification, version 0.2.0, where an agent is an npm package whose
`package.json` names its entry agents and where installing a package does nothing until a host composes it. The
repo's two contracts, `IAgentIdentity` and `IAgentPack`. The catalogue above. ADR 0130. And the older builder plan,
[F106.1](F106.1-agent-builder.md), which already sketches `AddPack` and `AddIdentity`. Each identity project also
embeds its `*.eval.json` beside its prompts, so an agent's eval already travels in its package and needed no choice.

## Louis's picks, 2026-11-29

Four choices went to him one at a time, each with three options.

**A host adds a whole agent with one Add method**, such as `agent.AddPuls()`. He picked it over a contract in
`LouisAgent.Composition` that a package's one class would implement (Fowler's Plugin pattern), and over a host that
finds every installed agent by scanning. It is Microsoft's own convention for a library: "use a single
`Add{GROUP NAME}` extension method to register all of the services required by a framework feature".

**An agent's packs stay separate packages that its package depends on**, and its Add method adds each one. A pack
added twice is added once. He picked it over packs kept inside the agent's package, which would end a pack being
taken or served over MCP on its own (ADR 0028), and over packs by name only, which leaves the host knowing every
pack as it does today.

**The work is a child of F140**, planned with the builder. He picked it over a feature of its own and over doing it
inside the bill checker.

**A pack's settings belong to the host, never to an agent.** An agent's Add method asks for a pack and passes no
settings, and the host sets each pack once. So two agents that ask for the same pack always mean the same pack, and
there is no conflict to detect. The question came from a review Louis brought on the same day: "You cannot simply
deduplicate by type if configuration is meaningful", and "I would avoid silently taking whichever registration
happened first". He picked this over comparing two agents' settings and stopping the host when they differ, which
needs every pack's settings to become a record, and over an instance of a pack per agent, which changes how the
catalogue and MCP name a pack. It follows Microsoft's guidance for library authors, where the library registers and
the consumer provides the configuration. The catalogue today refuses a pack's name twice, so nothing is taken
silently now either. An agent that truly needs its own setup of a shared pack can't have one under this pick, and
that case is planned when a real agent brings it.

## What it would look like

A host's program, once the builder exists, names each agent once:

```csharp
builder.Services.AddLouisAgent(agent => agent
    .AddAnthropic()
    .AddPuls()
    .AddBillChecker());
```

Inside Puls's own package sits the one method that knows what Puls needs:

```csharp
public static LouisAgentBuilder AddPuls(this LouisAgentBuilder agent) => agent
    .AddPack<RecipesPack>()
    .AddPack<ShopPricesPack>()
    .AddPack<WhereToBuyPack>()
    .AddPack<WebPack>()
    .AddPack<CalculatorPack>()
    .AddIdentity<PulsIdentity>();
```

The method passes no settings. The recipes pack and the shop-prices pack take settings today, read from the host's
environment, and under the pick above they stay the host's: how the builder hands a pack its settings is for
F140's plan. The names `LouisAgentBuilder`, `AddPack` and `AddIdentity` are F106.1's and may change then.

## What an agent package holds

"An agent is one package" needs saying exactly, so here is what is in it and what is not.

| In the package | What it is | Where it is today |
|---|---|---|
| Its identity | Who the agent is: its voice, its skills and its subagents, as embedded prompts, and the class that names its packs and whom it may ask | An identity project, such as `LouisAgent.Identities.Triage` |
| Its entry point | The one Add method a host calls | New with this child |
| Its pack dependencies | The packs it needs, as NuGet dependencies on their packages | Named as strings in `IAgentIdentity.Packs` today, and added by the host |
| Its eval definition | The `*.eval.json` beside its voice: the conversations, the facts and the criteria that prove it | Embedded in the identity's assembly already |
| Its metadata and version | The package's name, licence and version, the version read from a tag of the package's own name | As every framework package has them (ADR 0130) |

What is not in it is as important. A recorded eval run is not part of the package today: a run is evidence from
one model on one day, kept apart from the definition (ADR 0134), and whether one ever ships is still open below.
A pack's code is not in it either, only the dependency on the pack's package. And a pack's settings are not in it:
they belong to the host, as *Louis's picks* says, so an agent package carries defaults only for what is its own,
such as its default voice.

## Steps, as they look today

Each is one commit with its test written first. They come after the builder's own `AddPack` and `AddIdentity`.

1. **A pack asked for twice is held once, and an agent can't set it.** Two agents that both ask for the web pack
   give a catalogue with one. The test asks for the same pack twice and counts one, and a second test holds that
   the builder's call for an agent's pack takes no settings.
2. **A sample agent with its Add method**, as a package in the tests: an identity, one pack of its own and one
   shared pack. The test builds a host with only that one call and asks the agent a question on a fake model.
3. **The proof from outside the repository.** `LouisAgent.Packages.IntegrationTests` installs the sample agent's
   package into a project outside the repo and runs it, as ADR 0130 asks of every package.
4. **The starter uses it.** `demos/starter` adds its agent with one call, so `dotnet new louis-site` shows the
   pattern to whoever starts a site.
5. **The guide.** A page in `src/docs/guides/`, "Ship an agent as a package": the Add method, the pack
   dependencies, the eval file that travels with it, and the name the method takes.

## Done when

A project outside the repository installs one agent package and adds it with one line. The agent answers with its
own packs. A second agent that shares a pack loads beside it, with that pack held once.

## Left open for the plan

Four things are not settled, and each is a finding for Louis when the child's plan is written.

The first is the Add method's namespace. Microsoft recommends the `Microsoft.Extensions.DependencyInjection`
namespace for such methods, and ADR 0010 says a namespace is its folder path.

The second is how the host gives a pack its settings on the builder, now that an agent passes none: from the
environment as today, or named on the builder.

The third is whether a host's `IDENTITIES` and `PACKS` settings stay, now that an Add method names its packs in
code.

The fourth is whether a recorded eval run ships with the package, so whoever installs an agent can replay its proof
for free. The same review's view was that the definition belongs in the package and a recorded run "may be
environment-specific evidence".

One thing is left out on purpose. An agent on another server asked by its address (F127.3.2) is not part of this:
this is one host.

## Concepts

The idea behind it is the composition root: the one place where a program says what it is made of. Today that
place is a hand-written catalogue per host, and after this it is one line per agent. It sits under skill 20,
Extensibility, in [GOAL.md](../GOAL.md), and it serves skill 10, Multi-agent orchestration, since an agent that is
easy to install is easy to ask.

## Sources

- [Standard Agent Specification 0.2.0](https://standardagentspec.org), its packaging page
- [Microsoft, register groups of services with extension methods](https://learn.microsoft.com/aspnet/core/fundamentals/dependency-injection)
- [Microsoft, service registration](https://learn.microsoft.com/en-us/dotnet/core/extensions/dependency-injection/service-registration), `TryAdd` and `TryAddEnumerable`
- [Microsoft, options pattern guidance for library authors](https://learn.microsoft.com/dotnet/core/extensions/options-library-authors)
- [Fowler, Plugin](https://martinfowler.com/eaaCatalog/plugin.html)
- [The talk, as the conference wrote it up](https://ai.engineer/talks/the-future-is-domain-specific-agents)

---
[Plans](README.md) · [TODO](../../../TODO.md)
