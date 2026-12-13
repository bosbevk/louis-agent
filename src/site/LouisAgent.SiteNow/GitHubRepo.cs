using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using LouisAgent.Abstractions.Logging;
using LouisAgent.SiteNow.GitHub;
using LouisAgent.SiteNow.Messages;
using LouisAgent.SiteNow.Messages.Holes;
using LouisAgent.SiteNow.Reading.Commits;
using Microsoft.Extensions.Logging;

namespace LouisAgent.SiteNow;

/// <summary>
/// Reads recent public GitHub commits for the /now report. Project work and milestones come from the public work feed.
/// </summary>
public sealed class GitHubRepo(HttpClient http, ILogger<GitHubRepo> log)
{
    public const int MostCommitPages = 50;
    public NowOptions Options { get; init; } = NowOptions.Unset;

    private const string Repository = "bosbevk/louis-agent";
    private const string Branch = "main";
    private const string Api = "https://api.github.com";
    private const int PageSize = 100;
    private const string SinceFormat = "yyyy-MM-ddTHH:mm:ssZ";
    private const string ApiMediaType = "application/vnd.github+json";
    private const string ApiVersionHeader = "X-GitHub-Api-Version";
    private const string ApiVersion = "2022-11-28";
    private const string Bearer = "Bearer";

    /// <summary>Reads every recent commit on main, newest first, up to a bounded number of pages.</summary>
    public async Task<IReadOnlyList<Commit>> ReadCommitsAsync(DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var commits = new List<Commit>();
        for (int page = 1; page <= MostCommitPages; page++)
        {
            var read = await CommitPageAsync(since, page, cancellationToken);
            commits.AddRange(read.Select(commit => commit.ToCommit()));
            if (read.Count < PageSize) return commits;
        }

        var cutShort = new CommitsCutShortHoles(MostCommitPages, commits.Count);
        log.Log(LogLevel.Warning, NowLogMessage.CommitsCutShort, cutShort);
        return commits;
    }

    private async Task<IReadOnlyList<GitHubCommit>> CommitPageAsync(DateTimeOffset since, int page,
        CancellationToken cancellationToken)
    {
        string from = since.UtcDateTime.ToString(SinceFormat, CultureInfo.InvariantCulture);
        string address = $"{Api}/repos/{Repository}/commits?sha={Branch}&since={from}&per_page={PageSize}&page={page}";

        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Accept.ParseAdd(ApiMediaType);
        request.Headers.Add(ApiVersionHeader, ApiVersion);
        if (Options.GitHubToken is { } token)
            request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, token);

        using var response = await http.SendAsync(request, cancellationToken);
        if (RateLimit.TryRead(response, out var limit)) throw new GitHubLimitedException(limit, response.StatusCode);
        response.EnsureSuccessStatusCode();
        string answer = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonSerializer.Deserialize<List<GitHubCommit>>(answer, GitHubJson.Options) ?? [];
    }
}
