using System.Reflection;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web;
using Microsoft.Extensions.AI;
using DescriptionAttribute = System.ComponentModel.DescriptionAttribute;

namespace LouisAgent.Coding.Tests.Golden;

/// <summary>
/// Every tool whose description states a limit the host sets, across every toolset the coding agent has: each named
/// hole is filled from the tool's own values, so the model never reads a bare <c>{Name}</c>, and each value is one
/// a description uses, so none is stated that the model never sees.
/// </summary>
public class StatedValuesTests
{
    /// <summary>Every tool object of every toolset, built as the coding agent's engine builds them.</summary>
    private static IReadOnlyList<object> EveryToolObject()
    {
        string root = Path.GetTempPath();
        var options = new AgentOptions
        {
            WorkspaceRoot = root,
            SkillsDirectory = root,
            RatesUrl = null,
            AgentPeers = new Dictionary<string, Uri> { ["coder"] = new("http://coder.test/") },
            BrowserUrl = "http://browser.test:9222"
        };
        var limits = new EngineLimits();
        var context = new ToolsetContext(options, WebAccess.Create(options, null, limits.Web), limits);
        var toolsets = CodingPrompts.Catalog.Resolve(CodingPrompts.Catalog.Toolsets.Select(t => t.Name), context);
        return ToolsetCatalog.BuildTools(toolsets, context);
    }

    /// <summary>The tools that state a host's values, at least the ask tools, so the test can't pass on none.</summary>
    private static IReadOnlyList<object> StatingTools() =>
        [.. EveryToolObject().Where(tools => tools is IToolDescriptionValues)];

    /// <summary>No description of a tool that states a value keeps a hole the model would read as it is.</summary>
    [Test]
    public void EveryHole_IsFilled()
    {
        var unfilled = StatingTools().SelectMany(tools =>
        {
            var registry = new ToolRegistry(InMemoryAuditSink.Shared, AuditHashKey.Process, new HostLimits());
            registry.AddPublicMethods(tools);
            return registry.Live.OfType<AIFunction>()
                .SelectMany(tool => Holes(tool.Description).Select(hole => $"{tool.Name}: {hole}"));
        }).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(StatingTools(), Is.Not.Empty, "the coding agent's tools state the host's limits");
            Assert.That(unfilled, Is.Empty);
        });
    }

    /// <summary>Every value a tool gives is one of its descriptions' holes, so none is stated for nothing.</summary>
    [Test]
    public void EveryValue_IsOneADescriptionUses()
    {
        var unused = StatingTools().SelectMany(tools =>
        {
            var holes = DescriptionsOf(tools.GetType()).SelectMany(Holes).ToHashSet(StringComparer.Ordinal);
            return ((IToolDescriptionValues)tools).DescriptionValues.Keys
                .Where(key => !holes.Contains($"{{{key}}}"))
                .Select(key => $"{tools.GetType().Name}: {key}");
        }).ToList();

        Assert.That(unused, Is.Empty);
    }

    /// <summary>The descriptions a tool class writes, as its methods declare them, holes unfilled.</summary>
    private static IEnumerable<string> DescriptionsOf(Type tools) =>
        tools.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(method => method.GetCustomAttribute<DescriptionAttribute>()?.Description)
            .OfType<string>();

    /// <summary>
    /// Each named hole in a text: a brace, a name of letters and digits that starts with a letter, a brace.
    /// </summary>
    private static IEnumerable<string> Holes(string text)
    {
        for (int open = text.IndexOf('{'); open >= 0; open = text.IndexOf('{', open + 1))
        {
            int close = text.IndexOf('}', open);
            if (close < 0) yield break;
            string name = text[(open + 1)..close];
            if (name.Length > 0 && char.IsAsciiLetter(name[0]) && name.All(char.IsAsciiLetterOrDigit))
                yield return text[open..(close + 1)];
        }
    }
}
