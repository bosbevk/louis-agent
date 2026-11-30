using System.Text;

namespace LouisAgent.SiteNow;

/// <summary>
/// The /now reader's one setting, read once by the host: a read-only GitHub token, so the commits aren't held to the
/// sixty calls an hour GitHub gives anyone without one. Unset, GitHub is read as anyone reads it.
/// </summary>
/// <remarks>
/// A plain options record with a reader that takes the variable lookup, as the packs' options are, so a test needs no
/// real environment. It never writes its token out: a record would print every property, so it prints only whether a
/// token is set, and the token can't reach a log through it.
/// </remarks>
/// <seealso href="https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api">GitHub's REST API: rate limits</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record NowOptions
{
    /// <summary>The token, sent only to GitHub's REST API, never to a raw file. None by default.</summary>
    public string? GitHubToken { get; init; }

    /// <summary>The setting that holds the token.</summary>
    public const string GitHubTokenSetting = "NOW_GITHUB_TOKEN";

    /// <summary>No token: GitHub is read as anyone reads it.</summary>
    public static NowOptions Unset { get; } = new();

    /// <summary>Whether a token is set, which is all the options ever say of it.</summary>
    public bool HasGitHubToken => GitHubToken is not null;

    /// <summary>Reads the setting; the variable lookup is replaceable for tests.</summary>
    public static NowOptions FromEnvironment(Func<string, string?>? getVariable = null)
    {
        getVariable ??= Environment.GetEnvironmentVariable;
        string? token = getVariable(GitHubTokenSetting);
        return new NowOptions { GitHubToken = string.IsNullOrWhiteSpace(token) ? null : token.Trim() };
    }

    /// <summary>What the record prints between its braces: whether a token is set, never the token.</summary>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"{nameof(HasGitHubToken)} = {HasGitHubToken}");
        return true;
    }
}
