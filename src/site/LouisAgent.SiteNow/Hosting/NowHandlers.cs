using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Endpoints;
using LouisAgent.SiteNow.Messages;
using LouisAgent.Web.Now;
using Microsoft.AspNetCore.Http;
using NowAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Web.Now.NowReport>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.SiteNow.Hosting;

/// <summary>
/// The /now route: the report the cache holds, for the page to draw, or a 503 when GitHub has never been read, so the
/// page says it couldn't reach GitHub rather than show a report that was made up.
/// </summary>
/// <remarks>
/// A named method returning typed results, the check first as a guard clause. The report is written with its own
/// wire's options, the ones the page reads it with, not the API's, so a field the page doesn't know can't slip
/// through; the refusal is the API's own error shape, so the page reads it as it reads any other.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals and named endpoints</seealso>
public sealed class NowHandlers(NowCache cache)
{
    /// <summary>The report, kept or freshly read, or the 503 that says there is none yet.</summary>
    public async Task<NowAnswer> ReportAsync(CancellationToken cancellationToken)
    {
        var report = await cache.ReportAsync(cancellationToken);
        if (report is null) return ApiErrors.Unavailable(MessageText.Format(NowUserText.NoReportYet));

        return TypedResults.Json(report, NowJson.Options);
    }
}
