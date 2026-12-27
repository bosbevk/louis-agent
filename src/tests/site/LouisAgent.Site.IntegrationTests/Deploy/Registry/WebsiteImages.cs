using System.Text.Json;
using LouisAgent.Testing.Secrets.StandIns;

namespace LouisAgent.Site.IntegrationTests.Deploy.Registry;

/// <summary>
/// What a made-up Azure holds of one website: the versions its app runs, and the tags and manifests of its repository.
/// A test pushes versions, changes what it likes, and hands it all to the stand-in az.
/// </summary>
public sealed class WebsiteImages(string app, string repository)
{
    /// <summary>An index, as our build pushes one.</summary>
    public const string IndexKind = "application/vnd.oci.image.index.v1+json";

    /// <summary>An image, or the note on how it was built.</summary>
    public const string ImageKind = "application/vnd.oci.image.manifest.v1+json";

    private const string Registry = "acrpulsza";

    /// <summary>What each manifest says when it is opened, by its digest.</summary>
    private readonly Dictionary<string, string> _opened = [];

    /// <summary>The moment the test started, which every age counts back from.</summary>
    private readonly DateTime _now = DateTime.UtcNow;

    /// <summary>The image of each running version, by its full address, or null for one that names none.</summary>
    public List<string?> Online { get; } = [];

    /// <summary>The repository's tags.</summary>
    public List<RegistryEntry> Tags { get; } = [];

    /// <summary>The repository's manifests.</summary>
    public List<RegistryEntry> Manifests { get; } = [];

    /// <summary>The moment this long ago.</summary>
    public DateTime Before(TimeSpan age) => _now - age;

    /// <summary>Stores a version this old: its two parts, its index and its tag.</summary>
    public StoredVersion Push(string tag, TimeSpan age)
    {
        var version = new StoredVersion(tag);
        foreach (string part in version.Parts) PushUntagged(part, age);

        var pushed = Before(age);
        Manifests.Add(new RegistryEntry(version.Index, pushed, pushed) { Tags = [tag] });
        Tags.Add(new RegistryEntry(version.Index, pushed, pushed) { Name = tag });
        Open(version.Index, IndexKind, ImageKind, version.Parts);
        return version;
    }

    /// <summary>Stores this many versions, a day apart from yesterday back, the newest first.</summary>
    public StoredVersion[] PushDaily(int count) =>
    [
        .. Enumerable.Range(1, count).Select(days => TimeSpan.FromDays(days))
            .Select(age => Push($"{Before(age):yyyy-MM-dd-HHmm}", age))
    ];

    /// <summary>Stores an image with no tag, as a part is before its version arrives.</summary>
    public void PushUntagged(string digest, TimeSpan age)
    {
        Manifests.Add(new RegistryEntry(digest, Before(age), Before(age)));
        Open(digest, ImageKind, ImageKind);
    }

    /// <summary>Says what a manifest holds when it is opened: its kind, and its parts with theirs.</summary>
    public void Open(string digest, string kind, string partKind, params string[] parts)
    {
        Part[]? named = parts.Length == 0 ? null : [.. parts.Select(part => new Part(partKind, part))];
        var manifest = new Manifest(kind, named);
        _opened[digest] = JsonSerializer.Serialize(manifest, JsonSerializerOptions.Web);
    }

    /// <summary>Runs this version, beside any that runs already.</summary>
    public void PutOnline(StoredVersion version) => Online.Add($"{Registry}.azurecr.io/{repository}:{version.Tag}");

    /// <summary>Changes the version's line among the tags or among the manifests.</summary>
    public static void Change(
        List<RegistryEntry> entries, StoredVersion version, Func<RegistryEntry, RegistryEntry> change)
    {
        int at = entries.FindIndex(entry => entry.Digest == version.Index);
        entries[at] = change(entries[at]);
    }

    /// <summary>Takes a manifest away for good, with any tag on it, as the registry does.</summary>
    public void Delete(string digest)
    {
        Manifests.RemoveAll(entry => entry.Digest == digest);
        Tags.RemoveAll(entry => entry.Digest == digest);
    }

    /// <summary>The command that deletes one manifest, word for word.</summary>
    public string DeletionOf(string digest) => $"acr manifest delete -r {Registry} -n {repository}@{digest} --yes";

    /// <summary>What a script asks az, word for word, this version being the one it opens.</summary>
    public string Ask(AzQuestion question, StoredVersion version) => question switch
    {
        AzQuestion.Online => $"containerapp revision list -n {app} -g rg-louis-agent-za -o json",
        AzQuestion.Tags => $"acr repository show-tags -n {Registry} --repository {repository} --detail -o json",
        AzQuestion.Manifests => $"acr manifest list-metadata -r {Registry} -n {repository} -o json",
        AzQuestion.Parts => AskToOpen(version.Index),
        _ => throw new ArgumentOutOfRangeException(nameof(question), question, null)
    };

    /// <summary>
    /// A stand-in az that answers as an Azure holding all this would, each list in its own order, and that deletes
    /// whatever it is told to.
    /// </summary>
    public StandInAz ToStandIn()
    {
        var az = new StandInAz();
        AnswerNext(az);
        return az;
    }

    /// <summary>Has a stand-in answer by what Azure holds now, the next time it is asked.</summary>
    public void AnswerNext(StandInAz az)
    {
        var any = new StoredVersion("");
        az.GiveNext(Ask(AzQuestion.Online, any), Write(Online.Select(Revision.Of)));
        az.GiveNext(Ask(AzQuestion.Tags, any), Write(Tags.OrderBy(tag => tag.Name, StringComparer.Ordinal)));
        az.GiveNext(Ask(AzQuestion.Manifests, any),
            Write(Manifests.OrderBy(item => item.Digest, StringComparer.Ordinal)));
        foreach (var (digest, text) in _opened) az.GiveNext(AskToOpen(digest), text);
        foreach (string digest in Manifests.Select(manifest => manifest.Digest).OfType<string>())
            az.Give(DeletionOf(digest), "");
    }

    /// <summary>
    /// Has a stand-in answer one question in a way that is no answer, this version being the one it opens: from the
    /// first look on, or only once the script looks again.
    /// </summary>
    public void Spoil(StandInAz az, AzQuestion question, StoredVersion version, UnclearAnswer answer, bool atFirst)
    {
        string asked = Ask(question, version);
        string right = az.AnswerTo(asked);
        string text = answer switch
        {
            UnclearAnswer.Fails => right,
            UnclearAnswer.SaysNothing => "",
            UnclearAnswer.IsNotJson => "Please run az login.",
            UnclearAnswer.IsCutShort => right[..(right.LastIndexOf("},", StringComparison.Ordinal) + 1)],
            UnclearAnswer.HasAnotherShape => question == AzQuestion.Parts ? $"[{right}]" : "{\"value\":[]}",
            _ => throw new ArgumentOutOfRangeException(nameof(answer), answer, null)
        };
        int exitCode = answer == UnclearAnswer.Fails ? 1 : 0;
        if (atFirst) az.Give(asked, text, exitCode);
        else az.GiveNext(asked, text, exitCode);
    }

    /// <summary>The question that opens one manifest.</summary>
    private string AskToOpen(string digest) => $"acr manifest show -r {Registry} -n {repository}@{digest} --raw";

    /// <summary>A list as az prints it.</summary>
    private static string Write<T>(IEnumerable<T> list) => JsonSerializer.Serialize(list, JsonSerializerOptions.Web);

    /// <summary>A manifest as the registry keeps it, its kind and its parts alone.</summary>
    private sealed record Manifest(string MediaType, IReadOnlyList<Part>? Manifests);

    /// <summary>One part an index points at.</summary>
    private sealed record Part(string MediaType, string Digest);

    /// <summary>One running version of an app, as az lists it.</summary>
    private sealed record Revision(RevisionProperties Properties)
    {
        /// <summary>A running version started from this image, or with no container when there is none.</summary>
        public static Revision Of(string? image)
        {
            Container[] containers = image is null ? [] : [new Container(image)];
            return new Revision(new RevisionProperties(true, new Template(containers)));
        }
    }

    /// <summary>Whether the version runs, and what it was started from.</summary>
    private sealed record RevisionProperties(bool Active, Template Template);

    /// <summary>The containers of a version.</summary>
    private sealed record Template(IReadOnlyList<Container> Containers);

    /// <summary>One container's image.</summary>
    private sealed record Container(string Image);
}
