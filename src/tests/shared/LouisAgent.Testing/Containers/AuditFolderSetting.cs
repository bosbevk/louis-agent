using System.Text.Json;
using LouisAgent.Abstractions.Settings;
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
    public static string? Of(string programFolder, string environment) =>
        AuditRecord.FolderOf(ReadSettings(programFolder, environment));

    /// <summary>The workspace the program's settings name in that environment, or none when they leave it blank.</summary>
    public static string? WorkspaceOf(string programFolder, string environment) =>
        SettingText.Given(ReadSettings(programFolder, environment).WorkspaceRoot);

    /// <summary>
    /// Whether the audit folder lies outside the workspace, both as the settings name them. A workspace they leave
    /// blank is never outside, since the host finds its own at run time and it can't be shown here.
    /// </summary>
    public static bool IsOutsideTheWorkspace(string programFolder, string environment) =>
        WorkspaceOf(programFolder, environment) is { } workspace && IsOutside(programFolder, environment, workspace);

    /// <summary>
    /// Whether the audit folder lies outside the given workspace. A relative path is read from the program's folder,
    /// which is where the host runs from, Rider and <c>dotnet run</c> alike.
    /// </summary>
    public static bool IsOutside(string programFolder, string environment, string workspace)
    {
        string audit = Path.GetFullPath(Of(programFolder, environment)!, programFolder);
        return !ResolvedFolder.Of(audit).IsInside(ResolvedFolder.Of(Path.GetFullPath(workspace, programFolder)));
    }

    /// <summary>The agent's settings as the program's appsettings files and the environment's file give them.</summary>
    private static AgentOptions ReadSettings(string programFolder, string environment)
    {
        var agent = new AgentOptions();
        Read(Path.Combine(programFolder, "appsettings.json"), agent);
        Read(Path.Combine(programFolder, $"appsettings.{environment}.json"), agent);
        return agent;
    }

    // A later file's value wins, as the host's configuration lays them; a key it doesn't name keeps the one before.
    private static void Read(string file, AgentOptions agent)
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(file), Lenient);
        if (!settings.RootElement.TryGetProperty("Agent", out JsonElement section)) return;

        if (section.TryGetProperty(nameof(AgentOptions.WorkspaceRoot), out JsonElement workspace))
            agent.WorkspaceRoot = workspace.GetString() ?? "";
        if (section.TryGetProperty(nameof(AgentOptions.LogDirectory), out JsonElement logs))
            agent.LogDirectory = logs.GetString();
        if (section.TryGetProperty(nameof(AgentOptions.AuditDirectory), out JsonElement audit))
            agent.AuditDirectory = audit.GetString();
    }
}
