using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LouisAgent.Choices;
using LouisAgent.SiteNow.Reading;
using LouisAgent.Web.Now.Phases;

namespace LouisAgent.SiteNow.Reading.Notion;

/// <summary>
/// Reads typed work and milestone records from Notion's Tasks data source. It owns Notion's API version, request
/// shape, pagination and retry behavior; callers only receive local records.
/// </summary>
public sealed class NotionRepo(HttpClient http, NowOptions options)
{
    public const string ApiVersion = "2026-12-01";
    public const int PageSize = 100;
    private const int RetryCount = 3;
    private const string Api = "https://api.notion.com/v1";
    private static readonly HttpStatusCode GatewayTimeout529 = (HttpStatusCode)529;

    /// <summary>
    /// The properties the report is built from, named on every query, since Notion sends only each page's title
    /// unless a request names the properties it wants.
    /// </summary>
    private static readonly string[] PropertiesRead =
    [
        "Name", "Public on /now", "Kind", "Milestone number", "Status", "Expected", "Roadmap references", "Work ID",
        "Phase detail", "Fix details", "Children planned", "Phase", "Completed on"
    ];

    private static readonly string PropertiesQuery =
        string.Join("&", PropertiesRead.Select(name => $"filter_properties={Uri.EscapeDataString(name)}"));

    /// <summary>Reads every page in the configured Tasks data source and converts work and milestone records.</summary>
    public async Task<NotionCopy> ReadAsync(CancellationToken cancellationToken)
    {
        string token = options.NotionApiToken
                       ?? throw new InvalidOperationException("The Notion runtime token is not configured.");
        string dataSourceId = DataSourceId(options.TasksDataSourceId);
        var pages = await PagesAsync(token, dataSourceId, cancellationToken);

        var work = new List<NotionWorkItem>();
        var milestones = new List<NotionMilestone>();
        foreach (var page in pages)
        {
            if (!page.TryGetProperty("properties", out var properties)) continue;
            if (!Select(properties, "Public on /now").Equals("Public", StringComparison.OrdinalIgnoreCase)) continue;

            string kind = Select(properties, "Kind");
            string name = Text(properties, "Name");
            if (kind.Equals("Milestone", StringComparison.OrdinalIgnoreCase))
            {
                int? number = Number(properties, "Milestone number");
                if (number is null) continue;

                milestones.Add(new NotionMilestone(number.Value, MilestoneName(number.Value, name),
                    Select(properties, "Status"), Text(properties, "Expected"),
                    [.. ItemId.AllIn(Text(properties, "Roadmap references"))]));
                continue;
            }

            if (!IsWorkKind(kind)) continue;

            string workId = Text(properties, "Work ID");
            if (!ItemId.TryParse(workId, out var id)) continue;
            string status = Select(properties, "Status");
            if (status.Length == 0) continue;

            string detail = NowDetailReader.Read(status, kind, Text(properties, "Phase detail"),
                Text(properties, "Fix details")) ?? "";
            work.Add(new NotionWorkItem(id, name, status, CompletedOn(properties),
                Number(properties, "Children planned") ?? 0, Phase(Select(properties, "Phase")), detail));
        }

        return new NotionCopy(work, milestones);
    }

    /// <summary>Accepts only the task kinds the public report knows how to describe.</summary>
    private static bool IsWorkKind(string kind) =>
        kind.Equals("Feature", StringComparison.OrdinalIgnoreCase) ||
        kind.Equals("Fix", StringComparison.OrdinalIgnoreCase) ||
        kind.Equals("Cleanup", StringComparison.OrdinalIgnoreCase);

    /// <summary>Follows Notion's start cursor until every page is read.</summary>
    private async Task<IReadOnlyList<JsonElement>> PagesAsync(string token, string dataSourceId,
        CancellationToken cancellationToken)
    {
        var pages = new List<JsonElement>();
        string? cursor = null;
        do
        {
            var body = new Dictionary<string, object?> { ["page_size"] = PageSize };
            if (cursor is not null) body["start_cursor"] = cursor;
            string json = JsonSerializer.Serialize(body);
            using var response = await SendAsync(() =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post,
                    $"{Api}/data_sources/{Uri.EscapeDataString(dataSourceId)}/query?{PropertiesQuery}")
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                request.Headers.Add("Notion-Version", ApiVersion);
                return request;
            }, cancellationToken);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var root = document.RootElement;
            if (!root.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("Notion returned no results array for the Tasks data source.");

            pages.AddRange(results.EnumerateArray().Select(page => page.Clone()));
            bool hasMore = root.TryGetProperty("has_more", out var more) && more.ValueKind == JsonValueKind.True;
            cursor = hasMore && root.TryGetProperty("next_cursor", out var next) &&
                     next.ValueKind == JsonValueKind.String
                ? next.GetString()
                : null;
            if (hasMore && string.IsNullOrWhiteSpace(cursor))
                throw new InvalidDataException("Notion reported another Tasks page without a cursor.");
        } while (cursor is not null);

        return pages;
    }

    /// <summary>
    /// Retries HTTP 429 responses except the documented <c>public_api_request_blocked</c> refusal, and HTTP 529
    /// responses, honoring Notion's Retry-After value when supplied.
    /// </summary>
    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        for (int attempt = 0; ; attempt++)
        {
            using var request = requestFactory();
            var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            bool limited = response.StatusCode == HttpStatusCode.TooManyRequests ||
                           response.StatusCode == GatewayTimeout529;
            if (!limited) return response;
            if (response.StatusCode == HttpStatusCode.TooManyRequests &&
                await NotionRateLimit.IsConnectionBlockedAsync(response, cancellationToken)) return response;

            if (attempt >= RetryCount)
            {
                DateTimeOffset retryAt = DateTimeOffset.UtcNow + RetryDelay(response, attempt);
                response.Dispose();
                throw new NotionLimitedException(retryAt);
            }

            TimeSpan delay = RetryDelay(response, attempt);
            response.Dispose();
            await Task.Delay(delay, cancellationToken);
        }
    }

    private static TimeSpan RetryDelay(HttpResponseMessage response, int attempt)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta) return delta > TimeSpan.Zero ? delta : TimeSpan.Zero;
        if (retryAfter?.Date is { } date)
        {
            var until = date - DateTimeOffset.UtcNow;
            return until > TimeSpan.Zero ? until : TimeSpan.Zero;
        }

        double milliseconds = Math.Min(Math.Pow(2, attempt) * 1000 + Random.Shared.Next(250), 30_000);
        return TimeSpan.FromMilliseconds(milliseconds);
    }

    private static string DataSourceId(string? value)
    {
        string id = value?.Trim() ?? "";
        if (id.StartsWith("collection://", StringComparison.OrdinalIgnoreCase))
            id = id["collection://".Length..];
        if (!Guid.TryParse(id, out _))
            throw new InvalidOperationException("The Notion Tasks data source ID is not configured.");
        return id;
    }

    private static string Text(JsonElement properties, string name)
    {
        if (!properties.TryGetProperty(name, out var property)) return "";
        foreach (string key in new[] { "title", "rich_text" })
        {
            if (!property.TryGetProperty(key, out var runs) || runs.ValueKind != JsonValueKind.Array) continue;
            return string.Concat(runs.EnumerateArray().Select(run =>
                run.TryGetProperty("plain_text", out var plain) && plain.ValueKind == JsonValueKind.String
                    ? plain.GetString()
                    : run.TryGetProperty("text", out var text) && text.TryGetProperty("content", out var content)
                        ? content.GetString()
                        : ""));
        }

        return "";
    }

    private static string Select(JsonElement properties, string name)
    {
        if (!properties.TryGetProperty(name, out var property)) return "";
        foreach (string key in new[] { "select", "status" })
        {
            if (property.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Object &&
                value.TryGetProperty("name", out var selected))
                return selected.GetString() ?? "";
        }

        return "";
    }

    private static int? Number(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var property) &&
        property.TryGetProperty("number", out var value) &&
        value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32(out int number) ? number : null;

    private static DateOnly? CompletedOn(JsonElement properties)
    {
        if (!properties.TryGetProperty("Completed on", out var property) ||
            !property.TryGetProperty("date", out var date) || date.ValueKind != JsonValueKind.Object ||
            !date.TryGetProperty("start", out var start) || start.ValueKind != JsonValueKind.String)
            return null;

        return DateOnly.TryParse(start.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None,
            out var day) ? day : null;
    }

    private static WorkPhase? Phase(string value)
    {
        if (value.Equals("Waiting for evidence", StringComparison.OrdinalIgnoreCase)) return WorkPhase.Waiting;
        return SettingChoice.TryParse<WorkPhase>(value, out var phase) ? phase : null;
    }

    private static string MilestoneName(int number, string title)
    {
        string prefix = $"Milestone {number} · ";
        return title.StartsWith(prefix, StringComparison.Ordinal) ? title[prefix.Length..] : title;
    }
}
