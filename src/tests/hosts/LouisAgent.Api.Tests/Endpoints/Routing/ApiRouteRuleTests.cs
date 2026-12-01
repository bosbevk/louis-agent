using LouisAgent.Api.Endpoints.Routing;
using Microsoft.AspNetCore.Routing;

namespace LouisAgent.Api.Tests.Endpoints.Routing;

/// <summary>
/// The rules of the API's route table, held on the real table rather than a list kept beside it: every route is under
/// /v1, closed until the code opens it, named for a resource, with an action only as a POST's last word.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
public class ApiRouteRuleTests
{
    /// <summary>Words that would make a segment a verb: a path names a resource, the method what is done.</summary>
    private static readonly string[] Verbs = ["delete", "remove", "create", "add", "new", "update", "edit", "set"];

    /// <summary>The actions that are no create, read, replace or delete, each the last segment of a POST.</summary>
    private static readonly string[] Actions = ["cancel", "stage", "unstage", "discard", "merge"];

    /// <summary>How the routes a rule refuses are listed in its message, one to a line.</summary>
    private const string NextRoute = "\n  ";

    /// <summary>
    /// A route's literal segments: its pattern split on slashes, without the parameters (<c>{id}</c>, <c>{**name}</c>).
    /// </summary>
    private static string[] SplitWords(RouteEndpoint endpoint) =>
        ApiTestHost.ReadPattern(endpoint)
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(s => !s.StartsWith('{'))
            .ToArray();

    /// <summary>Every route but the probe is under /v1.</summary>
    [Test]
    public void EveryRouteButHealth_IsUnderV1()
    {
        using var app = ApiTestHost.Build();

        var outside = ApiTestHost.ListRoutes(app).Select(ApiTestHost.ReadPattern)
            .Where(pattern => pattern != "/health" && !pattern.StartsWith("/v1/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.That(outside, Is.Empty,
            $"Every route but /health is under /v1; these are not:{NextRoute}{string.Join(NextRoute, outside)}");
    }

    /// <summary>
    /// Only what isn't secret is open: the probe, the prices, the rates, the sizes a client checks, and the packs'
    /// feeds.
    /// </summary>
    [Test]
    public void TheOpenRoutes_AreTheProbeThePricesTheRatesTheLimitsAndTheFeeds()
    {
        using var app = ApiTestHost.Build();

        var open = ApiTestHost.ListRoutes(app)
            .Where(e => ApiTestHost.ReadAccess(e) == RouteAccess.Open)
            .Select(ApiTestHost.DescribeRoute)
            .Order(StringComparer.Ordinal);

        string[] expected =
        [
            "GET /health", "GET /v1/feeds", "GET /v1/feeds/{name}", "GET /v1/feeds/{name}/{id}", "GET /v1/limits",
            "GET /v1/prices", "GET /v1/rates", "GET /v1/rates/display"
        ];
        Assert.That(open, Is.EqualTo(expected),
            "A route is closed until the code opens it: only the probe, prices, rates, limits and feeds are open.");
    }

    /// <summary>A route takes the admin key exactly when it is under /v1/admin/.</summary>
    [Test]
    public void TheAdminRoutes_AreBehindTheAdminKey()
    {
        using var app = ApiTestHost.Build();

        var wrong = ApiTestHost.ListRoutes(app)
            .Where(e => IsAdminKey(e) != ApiTestHost.ReadPattern(e).StartsWith("/v1/admin/", StringComparison.Ordinal))
            .Select(ApiTestHost.DescribeRoute)
            .ToList();

        Assert.That(wrong, Is.Empty,
            $"A route is AdminKey if and only if it is under /v1/admin/:{NextRoute}{string.Join(NextRoute, wrong)}");
    }

    /// <summary>No segment of a path is a verb; the method is.</summary>
    [Test]
    public void NoSegment_IsAVerb()
    {
        using var app = ApiTestHost.Build();

        var wrong = ApiTestHost.ListRoutes(app)
            .Where(e => SplitWords(e).Intersect(Verbs).Any())
            .Select(ApiTestHost.DescribeRoute)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.That(wrong, Is.Empty,
            $"A path names a resource, and the method is the verb:{NextRoute}{string.Join(NextRoute, wrong)}");
    }

    /// <summary>An action word appears only as the last segment of a POST.</summary>
    [Test]
    public void AnAction_IsOnlyTheLastSegmentOfAPost()
    {
        using var app = ApiTestHost.Build();

        var wrong = ApiTestHost.ListRoutes(app)
            .SelectMany(e => MisplacedActions(e).Select(_ => ApiTestHost.DescribeRoute(e)))
            .ToList();

        Assert.That(wrong, Is.Empty,
            $"An action is the last segment of a POST:{NextRoute}{string.Join(NextRoute, wrong)}");
    }

    /// <summary>A resource has one name, plural, for the collection and its items.</summary>
    [Test]
    public void NoResource_IsNamedBothSingularAndPlural()
    {
        using var app = ApiTestHost.Build();
        var words = ApiTestHost.ListRoutes(app).SelectMany(SplitWords).ToHashSet();

        var pairs = words
            .SelectMany(w => PluralsOf(w).Where(words.Contains).Select(plural => $"{w} and {plural}"))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.That(pairs, Is.Empty,
            $"A resource has one name, plural, for the collection and its items: {string.Join(", ", pairs)}");
    }

    /// <summary>The route takes the admin key.</summary>
    private static bool IsAdminKey(RouteEndpoint endpoint) => ApiTestHost.ReadAccess(endpoint) == RouteAccess.AdminKey;

    /// <summary>The action words in a route that aren't the last segment of a POST, one for each.</summary>
    private static IEnumerable<string> MisplacedActions(RouteEndpoint endpoint)
    {
        var segments = ApiTestHost.ReadPattern(endpoint).Split('/', StringSplitOptions.RemoveEmptyEntries);
        bool isPost = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.SequenceEqual(["POST"]) == true;
        return segments.Where((segment, i) => Actions.Contains(segment) && !(i == segments.Length - 1 && isPost));
    }

    /// <summary>The ways a word's plural could be written: with s, with es, and a final y as ies.</summary>
    private static IEnumerable<string> PluralsOf(string word)
    {
        yield return $"{word}s";
        yield return $"{word}es";
        if (word.EndsWith('y')) yield return $"{word[..^1]}ies";
    }
}
