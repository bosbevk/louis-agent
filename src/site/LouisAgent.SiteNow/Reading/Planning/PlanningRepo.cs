using System.Net.Http.Json;

namespace LouisAgent.SiteNow.Reading.Planning;

/// <summary>Reads only the reviewed public feed from the framework repository without credentials.</summary>
public sealed class PlanningRepo(HttpClient http)
{
    private const string Address =
        "https://raw.githubusercontent.com/bosbevk/louis-agent/main/src/site/LouisAgent.SiteNow/public-work.json";

    /// <summary>One version of the feed supplies all milestones and work for a refresh.</summary>
    public async Task<PlanningCopy> ReadAsync(CancellationToken cancellationToken)
    {
        var rows = await http.GetFromJsonAsync<PlanningRow[]>(Address, cancellationToken);
        return PlanningFeed.Read(rows);
    }
}
