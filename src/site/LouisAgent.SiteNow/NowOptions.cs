using System.Globalization;
using System.Text;
using LouisAgent.Abstractions.Settings;

namespace LouisAgent.SiteNow;

/// <summary>
/// Optional GitHub commit reader credentials. The printed record omits the token.
/// </summary>
public sealed record NowOptions
{
    private readonly string? _gitHubToken;

    public string? GitHubToken
    {
        get => _gitHubToken;
        init => _gitHubToken = SettingText.Given(value);
    }

    public const string Section = "Now";
    public const string GitHubTokenSetting = $"{Section}:GitHubToken";

    public static NowOptions Unset { get; } = new();

    public bool HasGitHubToken => GitHubToken is not null;

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"{nameof(HasGitHubToken)} = {HasGitHubToken}");
        return true;
    }
}
