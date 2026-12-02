using LouisAgent.Abstractions.Settings;
using Microsoft.Extensions.Configuration;
// The data annotations' Url, the one the options validator reads.
using SettingAddress = System.ComponentModel.DataAnnotations.UrlAttribute;

namespace LouisAgent.Acp.Rider;

/// <summary>
/// Where Rider's MCP server is and whether to ask it for tools, the host's <c>Acp:Rider</c> section; the project path
/// is the one Rider knows the project by, in Docker the host's and not the container's.
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
public sealed class RiderOptions
{
    /// <summary>The section the settings are read from.</summary>
    public const string Section = "Acp:Rider";

    /// <summary>Rider's MCP server, on its default port, on this machine.</summary>
    public const string DefaultEndpoint = "http://127.0.0.1:64482";

    /// <summary>Rider's MCP endpoint, a web address; its default port unless set, a blank too.</summary>
    [SettingAddress]
    public string Endpoint
    {
        get;
        set => field = SettingText.Given(value) ?? DefaultEndpoint;
    } = DefaultEndpoint;

    /// <summary>Whether to ask Rider for its tools at start-up; on unless set false.</summary>
    public bool AutoDiscover { get; set; } = true;

    /// <summary>The path to tell Rider; none, the workspace root.</summary>
    public string? ProjectPath
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>Rider's settings from the host's configuration.</summary>
    public static RiderOptions From(IConfiguration configuration)
    {
        var options = new RiderOptions();
        configuration.GetSection(Section).Bind(options);
        return options;
    }
}
