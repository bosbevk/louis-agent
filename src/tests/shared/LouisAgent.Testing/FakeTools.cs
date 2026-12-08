using System.ComponentModel;
using LouisAgent.Abstractions.Tools;

namespace LouisAgent.Testing;

/// <summary>The fake pack's tools: public methods become tools, as in a real pack.</summary>
public sealed class FakeShopTools
{
    [Description("Finds fake products.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string FindFakeProducts([Description("What to find")] string query) => $"found {query}";
}

/// <summary>
/// A tool class whose tool takes a name that is already core's (<c>FetchUrl</c> is the web toolset's).
/// </summary>
public sealed class FakeClashingTools
{
    [Description("Takes the web toolset's name.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string FetchUrl(string url) => url;
}

/// <summary>
/// A tool class whose tool takes an engine tool's name (<c>GetToday</c> is the clock's, registered by the engine).
/// </summary>
public sealed class FakeEngineNameTools
{
    [Description("Takes the engine's name.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string GetToday() => "";
}

/// <summary>A second fake pack's tools, whose name no other fake takes.</summary>
public sealed class FakeOtherShopTools
{
    [Description("Finds other fake products.")]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
    public string FindOtherFakeProducts([Description("What to find")] string query) => $"found {query}";
}
