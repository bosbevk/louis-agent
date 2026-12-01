using System.Net;
using System.Text;
using LouisAgent.Api.Contracts.Admin.Imports;
using LouisAgent.Testing;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Imports;
using LouisAgent.Web.Storage;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Components.Imports;

/// <summary>
/// An upload's card takes a file for each slot, no bigger than the API's upload size, posts them to the preview
/// route, shows the report's facts, and offers Save only after a clean preview that changes something.
/// </summary>
public class ImportCardTests
{
    /// <summary>The upload: two files.</summary>
    private static readonly ImportRow Upload = new("prices", "Prices from a release.",
        [new ImportSlotRow("all-urban", "all urban areas"), new ImportSlotRow("provinces", "provinces")]);

    /// <summary>What the preview route answers: two new months.</summary>
    private const string Preview = """
                                   {"period":"June 2026 to July 2026","changes":2,"saved":false,
                                    "facts":[{"label":"New months","value":"June 2026, July 2026"}],"problems":[]}
                                   """;

    /// <summary>Both files chosen, Preview shows the facts and then offers Save.</summary>
    [Test]
    public void APreview_ShowsTheFacts_ThenOffersSave()
    {
        using var ctx = new BunitContext();
        var posted = new List<string>();
        var cut = Render(ctx, posted, uploadBytes: 1000);

        Assert.That(cut.Find("[data-part=import-card] button").HasAttribute("disabled"), Is.True, "no files yet");
        foreach (var input in cut.FindComponents<InputFile>())
            input.UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "release.xlsx"));
        cut.WaitForAssertion(() => Assert.That(
            cut.Find("[data-part=import-card] button").HasAttribute("disabled"), Is.False), TimeSpan.FromSeconds(10));
        cut.Find("[data-part=import-card] button").Click();

        cut.WaitForAssertion(() => Assert.That(cut.Find("[data-part=import-card] table").TextContent,
            Does.Contain("New months").And.Contain("June 2026, July 2026")), TimeSpan.FromSeconds(10));
        Assert.That(posted, Is.EqualTo(new[] { "/v1/admin/imports/prices/preview" }));
        Assert.That(cut.FindAll("[data-part=import-card] button").Select(b => b.TextContent.Trim()),
            Is.EqualTo(new[] { "Preview", "Save" }));
    }

    /// <summary>A file bigger than the upload size the API answers is refused in the card, and never sent.</summary>
    [Test]
    public void AFileOverTheApisUploadSize_IsRefused_AndNeverSent()
    {
        using var ctx = new BunitContext();
        var posted = new List<string>();
        var cut = Render(ctx, posted, uploadBytes: 2);

        cut.FindComponents<InputFile>()[0].UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "release.xlsx"));

        cut.WaitForAssertion(() => Assert.That(cut.Find("[data-part=import-card]").TextContent,
            Does.Contain("exceeds the maximum")), TimeSpan.FromSeconds(10));
        Assert.That(posted, Is.Empty);
    }

    /// <summary>
    /// The card over an API that answers its limits, with the upload size given, and the preview; what it posts is
    /// kept.
    /// </summary>
    private static IRenderedComponent<ImportCard> Render(BunitContext ctx, List<string> posted, long uploadBytes)
    {
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        string limits = $$"""{"file_bytes":10,"chat_file_bytes":20,"upload_bytes":{{uploadBytes}}}""";
        var handler = new StubHandler(request =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Post) posted.Add(path);
            string body = path == "/v1/limits" ? limits : Preview;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        });

        var settings = new ChatSettings();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        ctx.Services.AddSingleton(new AgentApi(client, settings));
        return ctx.Render<ImportCard>(p => p.Add(c => c.Form, new ImportForm(Upload)));
    }
}
