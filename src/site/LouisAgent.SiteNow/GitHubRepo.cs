using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using LouisAgent.Composition.Logging;
using LouisAgent.SiteNow.GitHub;
using LouisAgent.SiteNow.Messages;
using LouisAgent.SiteNow.Messages.Holes;
using LouisAgent.SiteNow.Reading;
using LouisAgent.SiteNow.Reading.Commits;
using Microsoft.Extensions.Logging;

namespace LouisAgent.SiteNow;

/// <summary>
/// Reads what the /now page is made from out of the public repository on GitHub: the TODO, the work log and the
/// roadmap as main holds them, and the commits on main in the last three weeks.
/// </summary>
/// <remarks>
/// Gateway: the one class that knows GitHub's addresses and the shape of its answers, so the cache and the readers
/// only ever see our own records. The files come raw from raw.githubusercontent.com; the commits from the REST API, a
/// hundred to a page, newest first, read while a page comes back full. A refusal that says the rate limit is spent
/// throws <see cref="GitHubLimitedException"/> with when it resets, and any other failure throws as
/// <see cref="HttpClient"/> does. The host gives the client its User-Agent, which GitHub requires. With a token in its
/// options, the REST API's calls carry it as a bearer token, so they count against the token's limit and not the
/// address's; a raw file needs none, so it never carries it. The client and the log are what it can't read without;
/// the options are a setting with a default, set by name. The client belongs to whoever handed it in, the host in a
/// host and the test in a test, so the reader only uses it and never disposes it.
/// </remarks>
/// <seealso href="https://docs.github.com/en/rest/commits/commits#list-commits">GitHub's REST API: list commits</seealso>
/// <seealso href="https://docs.github.com/en/rest/authentication/authenticating-to-the-rest-api">GitHub's REST API: authenticating</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md">ADR 0041: JSON through records</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed class GitHubRepo(HttpClient http, ILogger<GitHubRepo> log)
{
    /// <summary>
    /// The most pages of commits one round reads: about twice what three weeks took when it was measured, so a round
    /// stays bounded even if GitHub kept sending full pages.
    /// </summary>
    public const int MostCommitPages = 50;

    /// <summary>The token to send, when one is set. None by default, and GitHub is read as anyone reads it.</summary>
    public NowOptions Options { get; init; } = NowOptions.Unset;

    /// <summary>The repository the page reads, and the branch whose state it shows.</summary>
    private const string Repository = "bosbevk/louis-agent";

    private const string Branch = "main";

    /// <summary>Where GitHub serves a repository's files as they are, and where its REST API answers.</summary>
    private const string RawFiles = "https://raw.githubusercontent.com";

    private const string Api = "https://api.github.com";

    /// <summary>The three files the page is made from, by their paths in the repository.</summary>
    private const string TodoPath = "TODO.md";

    private const string WorkLogPath = "src/docs/work-log.md";
    private const string RoadmapPath = "ROADMAP.md";

    /// <summary>The most commits GitHub gives on one page, so a page with fewer is the last.</summary>
    private const int PageSize = 100;

    /// <summary>How the commits' query writes the moment they start from: ISO 8601 in UTC.</summary>
    private const string SinceFormat = "yyyy-MM-ddTHH:mm:ssZ";

    /// <summary>What GitHub's REST API asks a client to accept, and the version of it we read.</summary>
    private const string ApiMediaType = "application/vnd.github+json";

    private const string ApiVersionHeader = "X-GitHub-Api-Version";
    private const string ApiVersion = "2022-11-28";

    /// <summary>How a token is sent to the REST API: the scheme GitHub takes for every kind of token.</summary>
    private const string Bearer = "Bearer";

    /// <summary>One round: the three files, then every commit on main since the three weeks began.</summary>
    public async Task<RepositoryCopy> ReadAsync(RecentDays recent, CancellationToken cancellationToken)
    {
        string todo = await FileAsync(TodoPath, cancellationToken);
        string workLog = await FileAsync(WorkLogPath, cancellationToken);
        string roadmap = await FileAsync(RoadmapPath, cancellationToken);
        var commits = await CommitsAsync(recent.Start, cancellationToken);
        return new RepositoryCopy(todo, workLog, roadmap, commits);
    }

    /// <summary>One file as main holds it.</summary>
    private async Task<string> FileAsync(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{RawFiles}/{Repository}/{Branch}/{path}");
        return await AnswerAsync(request, cancellationToken);
    }

    /// <summary>
    /// Every commit on main since the moment given, a page at a time, newest first, up to the most pages a round
    /// reads. Past that it keeps the newest it read and logs that it stopped.
    /// </summary>
    private async Task<IReadOnlyList<Commit>> CommitsAsync(DateTimeOffset since, CancellationToken cancellationToken)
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

    /// <summary>One page of the commits on main since the moment given.</summary>
    private async Task<IReadOnlyList<GitHubCommit>> CommitPageAsync(DateTimeOffset since, int page,
        CancellationToken cancellationToken)
    {
        string from = since.UtcDateTime.ToString(SinceFormat, CultureInfo.InvariantCulture);
        string address = $"{Api}/repos/{Repository}/commits?sha={Branch}&since={from}&per_page={PageSize}&page={page}";

        // The REST API asks for its own media type and the version of the API the answer is read with.
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Accept.ParseAdd(ApiMediaType);
        request.Headers.Add(ApiVersionHeader, ApiVersion);
        // With a token the commits count against its own limit, not the address's sixty calls an hour.
        if (Options.GitHubToken is { } token)
            request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, token);

        string answer = await AnswerAsync(request, cancellationToken);
        return JsonSerializer.Deserialize<List<GitHubCommit>>(answer, GitHubJson.Options) ?? [];
    }

    /// <summary>
    /// Sends the request and gives back the answer's text, or throws: a spent rate limit with when it resets, any
    /// other failure as the client does.
    /// </summary>
    private async Task<string> AnswerAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await http.SendAsync(request, cancellationToken);
        if (RateLimit.TryRead(response, out var limit)) throw new GitHubLimitedException(limit, response.StatusCode);

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}
