using System.Net;
using System.Net.Http.Json;
using LouisAgent.Api.Contracts.Admin;
using LouisAgent.Api.Contracts.Admin.Imports;
using LouisAgent.Api.Config.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Endpoints.Admin.Imports;

/// <summary>
/// The packs' uploads over the API, behind the admin key: the list names a pack's upload and its files, a preview
/// hands the files to the pack and saves nothing, and a save asks the pack to keep them; files over the host's import
/// size are refused. The upload is the framework's fake; what a real pack reads from its files is that pack's own
/// tests'.
/// </summary>
public class ImportRouteTests
{
    /// <summary>The admin key the tests' host is given.</summary>
    private const string AdminKey = "admin-secret";

    /// <summary>The upload the host's one fake pack offers.</summary>
    private const string Upload = "test-upload";

    /// <summary>One file in the fake upload's one slot.</summary>
    private static ImportRequest OneFile() => new([new ImportFileBody("file", "prices.xlsx", [1, 2, 3])]);

    /// <summary>
    /// The API behind the admin key, with a pack that offers the fake upload, and the host's settings given, if any.
    /// </summary>
    private static async Task<(WebApplication App, HttpClient Client)> StartAsync(
        params (string Key, string Value)[] settings)
    {
        var uploads = new FakePack("uploads", imports: [new FakeImport(Upload)]);
        var app = ApiTestHost.Build(adminKey: AdminKey, morePacks: [uploads], services: (builder, _) =>
        {
            foreach (var (key, value) in settings) builder.Configuration[key] = value;
        });
        await app.StartAsync();
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("x-api-key", AdminKey);
        return (app, client);
    }

    /// <summary>The list names the upload, what it is, and the files it takes.</summary>
    [Test]
    public async Task TheList_NamesTheUploadAndItsFiles()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;

        var reply = await client.GetFromJsonAsync<ImportsReply>("/v1/admin/imports", AdminJson.SnakeCase);

        var row = reply!.Imports.Single(i => i.Name == Upload);
        Assert.That(row.Description, Is.EqualTo($"The {Upload} import"));
        Assert.That(row.Files.Select(f => f.Name), Is.EqualTo(new[] { "file" }));
    }

    /// <summary>
    /// The preview hands the files to the pack and says what saving them would store, saving nothing.
    /// </summary>
    [Test]
    public async Task ThePreview_ReadsTheFiles()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;

        var response =
            await client.PostAsJsonAsync($"/v1/admin/imports/{Upload}/preview", OneFile(), AdminJson.SnakeCase);
        var report = await response.Content.ReadFromJsonAsync<ImportReportReply>(AdminJson.SnakeCase);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(report!.Saved, Is.False);
        Assert.That(report.Changes, Is.EqualTo(1));
        // The fake reports each file by its slot and its name, so the pack got the file the request put there, name and
        // all.
        Assert.That(report.Facts.Select(f => (f.Label, f.Value)), Is.EqualTo(new[] { ("file", "prices.xlsx") }));
    }

    /// <summary>A save asks the pack to keep the files, and says it did.</summary>
    [Test]
    public async Task ASave_KeepsTheFiles()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;

        var response =
            await client.PostAsJsonAsync($"/v1/admin/imports/{Upload}/save", OneFile(), AdminJson.SnakeCase);
        var report = await response.Content.ReadFromJsonAsync<ImportReportReply>(AdminJson.SnakeCase);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(report!.Saved, Is.True);
        Assert.That(report.Problems, Is.Empty);
    }

    /// <summary>An upload no pack takes is a 404; no files is a 400; without the key it is refused.</summary>
    [Test]
    public async Task AnUnknownUpload_NoFiles_OrNoKey_AreRefused()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;

        var unknown =
            await client.PostAsJsonAsync("/v1/admin/imports/rent-prices/preview", OneFile(), AdminJson.SnakeCase);
        var empty = await client.PostAsJsonAsync($"/v1/admin/imports/{Upload}/preview", new ImportRequest([]),
            AdminJson.SnakeCase);
        var anonymous = app.GetTestClient();
        var noKey = await anonymous.GetAsync("/v1/admin/imports");

        Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(await unknown.Content.ReadAsStringAsync(), Does.Contain("rent-prices"));
        Assert.That(empty.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(noKey.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>
    /// Files over the host's upload size, set in <c>Api:Limits:UploadBytes</c>, are refused as too large, naming that
    /// size, and the pack never sees them.
    /// </summary>
    [Test]
    public async Task FilesOverTheHostsUploadSize_AreRefused_NamingIt()
    {
        var (app, client) = await StartAsync(($"{ApiSettingsBinding.LimitsSection}:UploadBytes", "2"));
        await using var _ = app;

        var response =
            await client.PostAsJsonAsync($"/v1/admin/imports/{Upload}/preview", OneFile(), AdminJson.SnakeCase);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
        Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("at most 2 B"));
    }

    /// <summary>
    /// A refusal says what the files come to as they are, never rounded down to the limit or to nothing: 900 KB
    /// against a host's 512 KB.
    /// </summary>
    [Test]
    public async Task ARefusal_SaysWhatTheFilesComeTo_AsTheyAre()
    {
        var (app, client) = await StartAsync(($"{ApiSettingsBinding.LimitsSection}:UploadBytes", "524288"));
        await using var _ = app;
        var large = new ImportRequest([new ImportFileBody("file", "prices.xlsx", new byte[900 * 1024])]);

        var response = await client.PostAsJsonAsync($"/v1/admin/imports/{Upload}/preview", large, AdminJson.SnakeCase);

        Assert.That(await response.Content.ReadAsStringAsync(),
            Does.Contain("The files come to 900 KB; an upload takes at most 512 KB."));
    }
}
