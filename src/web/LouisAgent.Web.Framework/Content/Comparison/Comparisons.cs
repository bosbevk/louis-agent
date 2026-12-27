using LouisAgent.Web.Controls.Lists;
using LouisAgent.Web.Controls.Tables;
using LouisAgent.Web.Framework.Content.Comparison.Parts;
using LouisAgent.Web.Words;

namespace LouisAgent.Web.Framework.Content.Comparison;

/// <summary>
/// louis-agent beside Microsoft Agent Framework and Semantic Kernel (F164.1, step 12, ADR 0110): what louis-agent does,
/// each held to a file of the repo, and what the others' own pages say, read on <see cref="ReadOn"/>, nothing more.
/// Where their pages say nothing of a topic, the cell says so, and never that they lack it.
/// </summary>
/// <remarks>
/// The page's rows as data, so the page only configures the framework's parts (ADR 0125), each list a dictionary
/// factory keyed by its parts (ADR 0132). The rows cover every part of the framework the others' pages also speak
/// to, so the site's plugin architecture shows beside theirs (Louis's pick of three, 2026-11-22, over the plugin rows
/// alone and over every part, where a row would read "Not stated" twice).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0110-a-page-says-what-it-is-in-one-head.md">ADR 0110: a page says what it is in one head</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class Comparisons
{
    /// <summary>The day the others' pages were read.</summary>
    public const string ReadOn = "2026-12-01";

    /// <summary>What a cell says when the others' pages say nothing of a topic.</summary>
    private const string NotStated = "Not stated";

    /// <summary>The three, across the top.</summary>
    public static readonly IReadOnlyList<string> Columns =
        ["louis-agent", "Microsoft Agent Framework", "Semantic Kernel"];

    /// <summary>Every row, by its topic.</summary>
    public static readonly PartWords<ComparisonTopic, ComparisonClaim> Claims =
        PartWords<ComparisonTopic, ComparisonClaim>.Of(topic => topic switch
        {
            // Where it runs comes first: it is louis-agent's to be proud of (Louis: "this is a selling point").
            ComparisonTopic.WhereItRuns => new ComparisonClaim("Where it runs",
                """
                On your own hardware. Docker on your own machine or server, no cloud agent service in between,
                and a local model through Ollama keeps every word on it
                """,
                "demos/louis-agent/docker/docker-compose.yml",
                "Foundry hosted agents, or your own web service, container or runtime", "Local deployment"),
            // What it takes to start comes second: its ease of use is the framework's core (Louis, 2026-11-23), told
            // as what each one's first sample needs, over a row on switching models and a count of Foundry's steps.
            ComparisonTopic.WhatTheFirstAnswerNeeds => new ComparisonClaim("What the first answer needs",
                """
                One provider's key in your user secrets, or no key at all with a local model.
                No cloud account, no model deployment, no role to assign
                """, "demos/louis-agent/hosts/LouisAgent.CodingApi/appsettings.json",
                "Its first C# sample calls a Foundry project with an Azure credential",
                "Its first .NET sample reads an Azure OpenAI deployment, endpoint and key"),
            ComparisonTopic.Languages => new ComparisonClaim("Languages", "C#, end to end, with its websites in Blazor",
                "louis-agent-solution.sln", ".NET, Python and Go, Go in public preview", "C#, Python and Java"),
            ComparisonTopic.BuiltOn => new ComparisonClaim("Built on",
                "Microsoft.Extensions.AI, one chat client for every provider",
                "src/docs/adr/0002-messages-api-tier-with-our-own-loop.md", NotStated, NotStated),
            ComparisonTopic.HowYouExtendIt => new ComparisonClaim("How you extend it",
                """
                An engine, identities and packs. An identity is who an agent is, a pack is what it can do,
                and you pick both at start-up
                """, "src/docs/adr/0027-engine-identities-and-packs.md",
                "Middleware, context providers and MCP clients",
                "Plugins from native code, prompt templates, OpenAPI or MCP"),
            ComparisonTopic.Tools => new ComparisonClaim("Tools", "Packs of tools, served to any client over MCP",
                "src/hosts/LouisAgent.Mcp/McpHost.cs", "Tools and MCP servers", "Plugins, OpenAPI and MCP"),
            ComparisonTopic.Prompts => new ComparisonClaim("Prompts",
                "Markdown files you read and edit. The system prompt is put together from them, the principles first",
                "src/docs/adr/0011-prompts-are-content.md", "Declarative agents in YAML, Agent Skills",
                "Prompt templates"),
            ComparisonTopic.SeveralAgents => new ComparisonClaim("Several agents",
                """
                Agents ask agents by their address, an identity or one of its subagents,
                and a subagent remembers the chat for a follow-up
                """, "src/engine/LouisAgent.Core/Delegation/Agents/AskAgentTools.cs",
                "Graph-based workflows, sequential, concurrent, handoff, group chat and Magentic",
                "Collaborating agents, Process Framework"),
            ComparisonTopic.WhereYouReachIt => new ComparisonClaim("Where you reach it",
                """
                The terminal, Rider's AI chat, an HTTP API that streams each turn,
                and MCP for a client that brings its own model
                """, "src/docs/projects/README.md",
                "A2A, AG-UI, MCP, an OpenAI Responses endpoint, and Microsoft 365 through Foundry hosted agents",
                NotStated),
            ComparisonTopic.LocalModels => new ComparisonClaim("Local models", "Ollama",
                "src/engine/LouisAgent.Core.Ollama/LouisAgent.Core.Ollama.csproj", "Ollama among its providers",
                "Ollama, LMStudio or ONNX"),
            ComparisonTopic.SessionsAndMemory => new ComparisonClaim("Sessions and memory",
                """
                Sessions survive a restart, kept in MongoDB for a set time after their last message,
                and a subagent's chat stays open for a follow-up
                """,
                "src/hosts/LouisAgent.Api/Sessions/Store/ISessionStore.cs",
                "Agent sessions, context providers for memory, workflow checkpoints",
                "Memory and vector database support"),
            ComparisonTopic.Guards => new ComparisonClaim("Guards",
                """
                Built in: an oversized tool result is summarised, a cut-off call is never run,
                and every fetch asks robots.txt first
                """, "src/docs/adr/0005-guard-the-context.md", "Middleware, tool approval",
                "Hooks and filters"),
            ComparisonTopic.Tracing => new ComparisonClaim("Tracing", "OpenTelemetry",
                "src/engine/LouisAgent.Core.Telemetry/OtlpTelemetry.cs", "Built-in OpenTelemetry",
                "Telemetry, hooks and filters"),
            ComparisonTopic.WhatARequestCost => new ComparisonClaim("What a request cost",
                "Every request priced in a ledger, shown in your currency",
                "src/engine/LouisAgent.Core/Hosting/UsageLedger.cs", "Token counts for cost tracking, in its telemetry",
                NotStated),
            ComparisonTopic.LimitsOnSpend => new ComparisonClaim("Limits on spend",
                "Budgets that warn, ask or stop, per chat, task, run, day or month",
                "src/hosts/LouisAgent.Api.Budgets/Check/BudgetCheck.cs", NotStated, NotStated),
            ComparisonTopic.MeasuringAnAgent => new ComparisonClaim("Measuring an agent",
                """
                Evals, one file of conversations beside the agent, graded by facts in code and a judge,
                and replayed for free from their recording
                """, "src/docs/adr/0134-an-eval-is-one-file-of-conversations.md",
                "A built-in evaluation framework on Microsoft.Extensions.AI.Evaluation, with Foundry's LLM-as-judge",
                NotStated),
            ComparisonTopic.AWebsiteWithTheAgent => new ComparisonClaim("A website with the agent",
                """
                Blazor sites built from parts. A site names its areas in one call, a pack brings its own screens,
                and the guide sits in the corner
                """, "src/docs/adr/0120-nothing-is-hand-wired-from-the-framework.md",
                "DevUI, a sample app for testing and debugging, not for production", NotStated),
            ComparisonTopic.UsersAndTenants => new ComparisonClaim("Users and tenants",
                """
                Accounts a site opts into, with sign-in by a passkey or an outside account such as Google,
                and one account per person, who can belong to several tenants
                """, "src/hosts/LouisAgent.Accounts/Tenants/Membership.cs",
                "Self-hosted, you operate the routes, identity and authorization, its hosting page says", NotStated),
            ComparisonTopic.WhereItComesFrom => new ComparisonClaim("Where it comes from",
                "Its own loop on Microsoft.Extensions.AI, not on Agent Framework",
                "src/docs/adr/0030-build-or-adopt.md",
                "The direct successor to Semantic Kernel and AutoGen",
                "Now Microsoft Agent Framework, its README says"),
            _ => throw new ArgumentOutOfRangeException(nameof(topic), topic, null)
        });

    /// <summary>Every row, in the table's order.</summary>
    public static IReadOnlyList<ComparisonClaim> All => Claims.InOrder;

    /// <summary>The rows as the table draws them.</summary>
    public static IReadOnlyList<ComparisonRow> Rows => [.. All.Select(claim => claim.Row)];

    /// <summary>The others' own pages, each linked, which their cells were read from.</summary>
    public static readonly PartWords<ComparisonSource, ComparisonSourcePage> Sources =
        PartWords<ComparisonSource, ComparisonSourcePage>.Of(source => source switch
        {
            ComparisonSource.AgentFrameworkOverview => new ComparisonSourcePage("The Agent Framework overview",
                "https://learn.microsoft.com/en-us/agent-framework/overview/"),
            ComparisonSource.AgentFrameworkHosting => new ComparisonSourcePage("Hosting an Agent Framework agent",
                "https://learn.microsoft.com/en-us/agent-framework/hosting/"),
            ComparisonSource.AgentFrameworkFirstAgent => new ComparisonSourcePage("Agent Framework's first agent",
                "https://learn.microsoft.com/en-us/agent-framework/get-started/your-first-agent"),
            ComparisonSource.AgentFrameworkOrchestrations => new ComparisonSourcePage(
                "Agent Framework's orchestrations",
                "https://learn.microsoft.com/en-us/agent-framework/workflows/orchestrations/"),
            ComparisonSource.AgentFrameworkToolApproval => new ComparisonSourcePage("Agent Framework's tool approval",
                "https://learn.microsoft.com/en-us/agent-framework/agents/tools/tool-approval"),
            ComparisonSource.AgentFrameworkObservability => new ComparisonSourcePage("Agent Framework's observability",
                "https://learn.microsoft.com/en-us/agent-framework/agents/observability"),
            ComparisonSource.AgentFrameworkDeclarativeAgents => new ComparisonSourcePage(
                "Agent Framework's declarative agents",
                "https://learn.microsoft.com/en-us/agent-framework/agents/declarative"),
            ComparisonSource.AgentFrameworkSkills => new ComparisonSourcePage("Agent Framework's Agent Skills",
                "https://learn.microsoft.com/en-us/agent-framework/agents/skills"),
            ComparisonSource.AgentFrameworkDevUi => new ComparisonSourcePage("Agent Framework's DevUI",
                "https://learn.microsoft.com/en-us/agent-framework/integrations/by-component/ui/devui/"),
            ComparisonSource.AgentFrameworkCheckpoints => new ComparisonSourcePage(
                "Agent Framework's workflow checkpoints",
                "https://learn.microsoft.com/en-us/agent-framework/workflows/checkpoints"),
            ComparisonSource.AgentFrameworkEvaluation => new ComparisonSourcePage("Agent Framework's evaluation",
                "https://learn.microsoft.com/en-us/agent-framework/agents/evaluation"),
            ComparisonSource.SemanticKernelOverview => new ComparisonSourcePage("The Semantic Kernel overview",
                "https://learn.microsoft.com/en-us/semantic-kernel/overview/"),
            ComparisonSource.SemanticKernelOnGitHub => new ComparisonSourcePage("Semantic Kernel on GitHub",
                "https://github.com/microsoft/semantic-kernel"),
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, null)
        });

    /// <summary>The sources as a term list shows them, each its link.</summary>
    public static IReadOnlyList<Term> SourceTerms =>
        [.. Sources.InOrder.Select(source => new Term([ReadOn], $"[{source.Name}]({source.Address})"))];
}
