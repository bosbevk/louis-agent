using System.Globalization;
using System.Text;
using LouisAgent.Abstractions.Settings;

namespace LouisAgent.SiteNow;

/// <summary>
/// Settings for the /now data sources. GitHub remains for public commit history; Notion is the authority for work and
/// milestone records. Tokens are kept out of the record's printed form.
/// </summary>
public sealed record NowOptions
{
    private readonly string? _gitHubToken;
    private readonly string? _notionApiToken;
    private readonly string? _tasksDataSourceId;
    private readonly string? _docsDataSourceId;

    public string? GitHubToken
    {
        get => _gitHubToken;
        init => _gitHubToken = SettingText.Given(value);
    }

    public string? NotionApiToken
    {
        get => _notionApiToken;
        init => _notionApiToken = SettingText.Given(value);
    }

    public string? TasksDataSourceId
    {
        get => _tasksDataSourceId;
        init => _tasksDataSourceId = SettingText.Given(value);
    }

    public string? DocsDataSourceId
    {
        get => _docsDataSourceId;
        init => _docsDataSourceId = SettingText.Given(value);
    }

    public const string Section = "Now";
    public const string GitHubTokenSetting = $"{Section}:GitHubToken";
    public const string NotionApiTokenSetting = $"{Section}:NotionApiToken";
    public const string TasksDataSourceIdSetting = $"{Section}:TasksDataSourceId";
    public const string DocsDataSourceIdSetting = $"{Section}:DocsDataSourceId";

    public static NowOptions Unset { get; } = new();

    public bool HasGitHubToken => GitHubToken is not null;
    public bool HasNotionApiToken => NotionApiToken is not null;

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"{nameof(HasGitHubToken)} = {HasGitHubToken}, ");
        builder.Append($"{nameof(HasNotionApiToken)} = {HasNotionApiToken}");
        return true;
    }
}
