using LouisAgent.Abstractions.Settings;

namespace LouisAgent.Core.Mcp;

/// <summary>
/// One server a host names: where it is, whether its word about its tools is trusted, which of its tools the agent
/// may have, the hash a person copied to say they read them, whether the agent may read the links its tools give, and
/// an optional built-in skill that tells the agent how to use them.
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
public sealed class McpServerOptions
{
    /// <summary>The server's one address, with no user or password in it.</summary>
    public string? Address
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Whether the server's own hints about its tools are believed.</summary>
    public bool Trusted { get; set; }

    /// <summary>The names, as the server gives them, of the tools the agent may have.</summary>
    public List<string> Tools { get; set; } = [];

    /// <summary>The hash of those tools a person copied here; without it the server stays off.</summary>
    public string? Hash
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Whether the agent may read the links this server's tools give, with a tool for it.</summary>
    public bool ReadsLinks { get; set; }

    /// <summary>The built-in skill that tells the agent how to use this server's tools, if any.</summary>
    public string? Skill
    {
        get;
        set => field = SettingText.Given(value);
    }
}
