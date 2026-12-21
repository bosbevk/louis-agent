using LouisAgent.Api.Evals.Testing;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Anthropic;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Web;
using LouisAgent.Evals.Files.Json;
using LouisAgent.Identities.Guide;
using LouisAgent.Site.Tests.Host.Agents;

namespace LouisAgent.Site.Tests.Guide.Evals;

/// <summary>
/// The guide's eval, replayed from the recordings kept in git: every fact of every turn is met, with no key and no
/// model. A change to the guide's prompt or its tools asks the recording something it doesn't hold, and this turns red
/// until a live run records again. A change to what a tool reads doesn't: the tools' answers are played back too.
/// </summary>
public class GuideEvalReplayTests
{
    /// <summary>Where the guide's eval recordings are kept, a folder of its own beside each other eval's.</summary>
    private static readonly string Recordings =
        Path.Combine(TestPaths.RepoRoot, "src", "site", "recordings", "evals", "guide");

    /// <summary>
    /// A docs folder with nothing in it: the replay plays back what the docs tools answered on the live run, so the
    /// guide must never need a doc here, or a docs edit would turn this red.
    /// </summary>
    private static readonly Lazy<string> NoDocs = new(() =>
        Directory.CreateTempSubdirectory("guide-no-docs-").FullName);

    /// <summary>
    /// The settings the site's container runs the guide with (its compose file and its tracked model settings), with
    /// an empty docs folder and a key that is never used, since nothing calls a model.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> SiteSettings = new Dictionary<string, string>
    {
        ["Llm:Profile"] = "anthropic",
        ["Llm:Profiles:anthropic:Provider"] = "anthropic",
        ["Llm:Profiles:anthropic:Alias"] = "haiku",
        ["Llm:Profiles:anthropic:Model"] = "claude-haiku-5-5",
        ["Llm:Profiles:anthropic:Thinking"] = "low",
        ["Llm:Profiles:anthropic:ApiKey"] = "replay-only-never-sent",
        ["Agent:HostTimeZone"] = "Africa/Johannesburg",
        ["Agent:HostCulture"] = "en-ZA",
        ["Agent:StreamPace"] = "true",
        ["Packs:Leads:To"] = "louismarais0@gmail.com",
        ["Packs:Leads:From"] = "guide@louis-agent.dev",
        ["Packs:Leads:ApiKey"] = "replay-only-never-sent",
        ["Api:Door:Identities:0"] = "louis-agent-guide",
        ["Api:Door:Identities:1"] = "seemeeu-guesthouse",
        ["Api:Door:Identities:2"] = "wheatfield-kitchen",
        ["Api:Door:Identities:3"] = "koringland-attorneys",
        ["Api:Door:SessionsPerDay"] = "50",
        ["Agent:AgentPeers:self"] = "http://localhost:8080",
        ["Agent:PeerKeys:self"] = "replay-only-never-sent",
        ["Packs:Docs:Root"] = NoDocs.Value,
        ["Agent:PricesFile"] = Path.Combine(TestPaths.RepoRoot, "src", "site", "config", "prices.json"),
        ["Agent:RatesFile"] = Path.Combine(TestPaths.RepoRoot, "src", "site", "config", "rates.json")
    };

    /// <summary>What the site's program composes besides its catalogue: the web and its one model provider.</summary>
    private static readonly HostServices Services = new(WebAccess.Create, Providers: [AnthropicProvider.Instance]);

    /// <summary>
    /// The site's catalogue, made once for both replays when the first asks for it, its settings set by then: a
    /// second catalogue would bring its prompts again, which the engine refuses.
    /// </summary>
    private static readonly Lazy<AgentCatalog> Catalogue = new(SiteCatalogue.FromEnvironment);

    /// <summary>
    /// Settings left in the environment, as a container or CI would set them: a door naming another identity first,
    /// a session store no API has, and a content root that isn't there.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> Strays = new Dictionary<string, string>
    {
        ["Api__Door__Identities__0"] = "not-the-guide",
        ["Api__Sessions__Store"] = "not-a-store",
        ["ASPNETCORE_CONTENTROOT"] = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))
    };

    /// <summary>
    /// An environment the host would read as Development: these hold the replay's pinned environment only, and the
    /// replay passes with them whether it is pinned or not.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> PinGuards = new Dictionary<string, string>
    {
        ["ASPNETCORE_ENVIRONMENT"] = "Development",
        ["DOTNET_ENVIRONMENT"] = "Development"
    };

    /// <summary>The settings files a web host reads from its content root in Production.</summary>
    private static readonly IReadOnlyList<string> ContentRootSettingsFiles =
        ["appsettings.json", "appsettings.Production.json"];

    /// <summary>A settings file cut off halfway, which no configuration reader can parse.</summary>
    private const string MalformedSettings = """{ "Api": { "ApiKey": """;

    /// <summary>
    /// Every fact of every turn of the guide's eval is met in the replay, and every conversation of the eval is
    /// replayed, over no docs at all: the baseline's first repeat of each is kept, so a conversation with no recording
    /// fails here, and so does one whose tools' answers weren't recorded.
    /// </summary>
    [Test]
    public async Task TheGuidesEval_ReplayedFromItsRecordings_MeetsEveryFact_InEveryConversation_OverNoDocs()
    {
        var replayed = await EvalReplay.AssertFactsMetAsync(() => Catalogue.Value, Services, SiteSettings, "guide",
            Recordings);

        Assert.That(replayed, Is.EqualTo(ReadEveryConversation()));
    }

    /// <summary>
    /// The API's settings and the host's own left in the process's environment don't reach the replay's API: its
    /// environment and content root are pinned and it reads only the settings it is handed, so the replay passes.
    /// </summary>
    [Test]
    public async Task StraySettingsInTheEnvironment_DoNotChangeTheReplay()
    {
        var left = Strays.Concat(PinGuards).ToDictionary(stray => stray.Key, stray => stray.Value);
        var before = left.Keys.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        foreach (var (name, value) in left) Environment.SetEnvironmentVariable(name, value);
        try
        {
            // A stray that leaks fails the replay, and the failure under this message names the setting it read.
            IReadOnlyList<string> replayed = [];
            string strays = string.Join(", ", left.Select(stray => $"{stray.Key}={stray.Value}"));
            await Assert.ThatAsync(
                async () => replayed = await EvalReplay.AssertFactsMetAsync(() => Catalogue.Value, Services,
                    SiteSettings, "guide", Recordings), Throws.Nothing,
                $"A stray setting in the environment reached the replay's API, one of {strays}");

            Assert.That(replayed, Is.EqualTo(ReadEveryConversation()));
        }
        finally
        {
            foreach (var (name, value) in before) Environment.SetEnvironmentVariable(name, value);
        }
    }

    /// <summary>
    /// Settings files in the replay's content root, the test's output folder, that no host could read don't reach the
    /// replay's API: it reads only the settings it is handed, so the replay passes. The files the build copied there
    /// are put back as they were after.
    /// </summary>
    [Test]
    [NonParallelizable]
    public async Task MalformedSettingsFilesInTheContentRoot_DoNotStopTheReplay()
    {
        var kept = ContentRootSettingsFiles
            .Select(name => SettingsFileCopy.From(Path.Combine(AppContext.BaseDirectory, name)))
            .ToList();
        foreach (var file in kept) File.WriteAllText(file.Path, MalformedSettings);
        try
        {
            // A file that is read fails the replay, and the failure under this message names the file's error.
            IReadOnlyList<string> replayed = [];
            string files = string.Join(", ", ContentRootSettingsFiles);
            await Assert.ThatAsync(
                async () => replayed = await EvalReplay.AssertFactsMetAsync(() => Catalogue.Value, Services,
                    SiteSettings, "guide", Recordings), Throws.Nothing,
                $"A settings file in the content root reached the replay's API, one of {files}");

            Assert.That(replayed, Is.EqualTo(ReadEveryConversation()));
        }
        finally
        {
            foreach (var file in kept) file.PutBack();
        }
    }

    /// <summary>
    /// A product whose own settings already hold the API's key, in any letter case, still replays: the replay's key
    /// stands in its place, and the replay passes.
    /// </summary>
    [Test]
    public async Task SettingsThatAlreadyHoldTheApiKey_StillReplay()
    {
        var settings = new Dictionary<string, string>(SiteSettings) { ["api:apikey"] = "the-products-own-key" };

        var replayed = await EvalReplay.AssertFactsMetAsync(() => Catalogue.Value, Services, settings, "guide",
            Recordings);

        Assert.That(replayed, Is.EqualTo(ReadEveryConversation()));
    }

    /// <summary>The ids of every conversation in the guide's eval file, in the file's order.</summary>
    private static IEnumerable<string> ReadEveryConversation()
    {
        using var file = new StreamReader(new GuideIdentity().Prompts
            .GetFileInfo("agents/louis-agent-guide/guide.eval.json").CreateReadStream());
        return EvalFileReader.Read(file.ReadToEnd()).Conversations.Select(conversation => conversation.Id).ToList();
    }

    /// <summary>
    /// A file of the test's output folder as the build left it, so a test that writes over it can put it back, its
    /// time too, and the next build still sees it as copied.
    /// </summary>
    private sealed record SettingsFileCopy(string Path, byte[]? Bytes, DateTime WrittenUtc)
    {
        /// <summary>The file as it is now, or none if the build copied none.</summary>
        public static SettingsFileCopy From(string path) => File.Exists(path)
            ? new SettingsFileCopy(path, File.ReadAllBytes(path), File.GetLastWriteTimeUtc(path))
            : new SettingsFileCopy(path, null, default);

        /// <summary>Puts the file back as it was, or takes it away if there was none.</summary>
        public void PutBack()
        {
            if (Bytes is null)
            {
                File.Delete(Path);
                return;
            }

            File.WriteAllBytes(Path, Bytes);
            File.SetLastWriteTimeUtc(Path, WrittenUtc);
        }
    }
}
