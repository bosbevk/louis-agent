using System.Text.Json;
using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting.Audit;

namespace LouisAgent.Testing.Containers;

/// <summary>
/// Where a program keeps its audit record in one place it runs: that place's settings file read over its
/// appsettings.json, and the folder worked out as its host works it out.
/// </summary>
public static class AuditFolderSetting
{
    /// <summary>
    /// The files a host's settings may hold comments and trailing commas in, as .NET's reader allows.
    /// </summary>
    private static readonly JsonDocumentOptions Lenient = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>The audit folder the program's settings give in that environment, or none.</summary>
    public static string? Of(string programFolder, string environment)
    {
        var agent = new AgentOptions();
        Read(Path.Combine(programFolder, "appsettings.json"), agent);
        Read(Path.Combine(programFolder, $"appsettings.{environment}.json"), agent);
        return AuditRecord.FolderOf(agent);
    }

    // A later file's value wins, as the host's configuration lays them; a key it doesn't name keeps the one before.
    private static void Read(string file, AgentOptions agent)
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(file), Lenient);
        if (!settings.RootElement.TryGetProperty("Agent", out JsonElement section)) return;

        if (section.TryGetProperty(nameof(AgentOptions.LogDirectory), out JsonElement logs))
            agent.LogDirectory = logs.GetString();
        if (section.TryGetProperty(nameof(AgentOptions.AuditDirectory), out JsonElement audit))
            agent.AuditDirectory = audit.GetString();
    }
}
