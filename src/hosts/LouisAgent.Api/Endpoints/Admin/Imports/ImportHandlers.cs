using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Messages.Holes.Admin;
using LouisAgent.Composition.Messages;
using LouisAgent.Composition.Packs.Imports;
using LouisAgent.Composition.Web.Fetching;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Contracts.Admin;
using LouisAgent.Api.Contracts.Admin.Imports;
using LouisAgent.Api.Messages;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Messages;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ImportAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.Admin.Imports.ImportReportReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Endpoints.Admin.Imports;

/// <summary>
/// The admin portal's uploads: the list of what the packs take, and an upload's preview and save, its files within the
/// host's import size. The API knows no pack: it finds the upload by name in the catalogue and passes the files on
/// (ADR 0027).
/// </summary>
/// <remarks>
/// Named endpoints returning <c>TypedResults</c> (ADR 0045, 0051), guard clauses first. The files come as JSON with
/// their bytes in base64, as a session's attachments do, so the page needs no form and the API no antiforgery.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
internal static class ImportHandlers
{
    /// <summary>A megabyte, as a refusal says what the files come to.</summary>
    private const long Megabyte = 1024 * 1024;

    /// <summary>Every upload the packs take, with its files.</summary>
    public static JsonHttpResult<ImportsReply> GetImports(AgentEngineFactory engines) =>
        TypedResults.Json(new ImportsReply([.. engines.Catalog.Imports.Select(RowOf)]), AdminJson.SnakeCase);

    /// <summary>What saving the files would store, with nothing saved.</summary>
    public static Task<ImportAnswer> PostPreview(string name, ImportRequest? body, AgentEngineFactory engines,
        [FromServices] ApiLimits limits, CancellationToken cancellationToken) =>
        Run(name, body, engines, limits, (import, files) => import.PreviewAsync(files, cancellationToken));

    /// <summary>Saves what the preview listed.</summary>
    public static Task<ImportAnswer> PostSave(string name, ImportRequest? body, AgentEngineFactory engines,
        [FromServices] ApiLimits limits, CancellationToken cancellationToken) =>
        Run(name, body, engines, limits, (import, files) => import.SaveAsync(files, cancellationToken));

    /// <summary>Finds the upload, checks the files against the host's import size, and hands them to it.</summary>
    private static async Task<ImportAnswer> Run(string name, ImportRequest? body, AgentEngineFactory engines,
        ApiLimits limits, Func<IDataImport, IReadOnlyList<ImportFile>, Task<ImportReport>> act)
    {
        if (engines.Catalog.Import(name) is not { } import)
        {
            var unknown = new UnknownImportHoles(name);
            return ApiErrors.NotFound(MessageText.Format(ApiUserText.UnknownImport, unknown));
        }

        if (body?.Files is not { Count: > 0 } files)
            return ApiErrors.BadRequest(MessageText.Format(ApiUserText.ImportNoFiles));

        long bytes = files.Sum(file => (long)(file.Content?.Length ?? 0));
        if (bytes > limits.ImportBytes)
        {
            var tooLarge = new ImportTooLargeHoles($"{bytes / Megabyte}", new ByteSize(limits.ImportBytes).Text);
            return ApiErrors.TooLarge(MessageText.Format(ApiUserText.ImportTooLarge, tooLarge));
        }

        var report = await act(import, [.. files.Select(f => new ImportFile(f.Slot, f.FileName, f.Content ?? []))]);
        return TypedResults.Json(ReplyOf(report), AdminJson.SnakeCase);
    }

    /// <summary>The row for one upload.</summary>
    private static ImportRow RowOf(IDataImport import) =>
        new(import.Name, import.Description,
            [.. import.Files.Select(slot => new ImportSlotRow(slot.Name, slot.Description))]);

    /// <summary>The reply for a report.</summary>
    private static ImportReportReply ReplyOf(ImportReport report) =>
        new(report.Period, report.Changes, report.Saved,
            [.. report.Facts.Select(fact => new ImportFactRow(fact.Label, fact.Value))], report.Problems);
}
