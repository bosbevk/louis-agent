using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LouisAgent.Core.Prompting.Headers.Agent;
using LouisAgent.Core.Prompting.Headers.Agent.Drafting;
using LouisAgent.Core.Prompting.Headers.Agent.Library;
using LouisAgent.Core.Prompting.Headers.Agent.Library.Remote;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Replies.Skills.Library;

namespace LouisAgent.Core.Tests.Prompting.Headers.Agent.Library.Remote;

/// <summary>
/// A host that doesn't own the skills asks the owner for each: the approved list when it changed, a snapshot of the
/// version a chat may run, a decision with its hash. What runs is the owner's snapshot, gone after the run, and an
/// owner that can't be reached refuses in words for the model, with nothing decided or run.
/// </summary>
public class RemoteSkillLibraryTests
{
    /// <summary>The owner's address in these tests; nothing listens there.</summary>
    private static readonly Uri Owner = new("http://owner.test/");

    private string _copies = "";

    /// <summary>A folder of its own for each test's copies.</summary>
    [SetUp]
    public void MakeTheCopiesFolder() => _copies = Directory.CreateTempSubdirectory("remote-skills-").FullName;

    /// <summary>The folder goes with the test.</summary>
    [TearDown]
    public void RemoveTheCopiesFolder() => Directory.Delete(_copies, recursive: true);

    /// <summary>A skill's files as the owner sends them, its script printing this.</summary>
    private static SkillFilesReply Files(string name, string script, string? hash = null) =>
        new(name,
        [
            new SkillFileReply("SKILL.md", Encoding.UTF8.GetBytes(
                $"---\nname: {name}\ndescription: Counts.\nmetadata:\n  script: scripts/run.py\n---\n# Count\n")),
            new SkillFileReply("parameters.schema.json", """{ "type": "object", "properties": {} }"""u8.ToArray()),
            new SkillFileReply("scripts/run.py", Encoding.UTF8.GetBytes(script))
        ])
        { Hash = hash };

    /// <summary>An answer of this record, as the owner writes it.</summary>
    private static HttpResponseMessage Json<T>(T body) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(body, options: SessionJson.SnakeCase) };

    /// <summary>A library on an owner that answers through this handler.</summary>
    private RemoteSkillLibrary Library(StubHandler owner) =>
        new(new HttpClient(owner) { BaseAddress = Owner }, _copies);

    /// <summary>
    /// The approved skills are the owner's, said changed once; asked again with the tag it has, the owner says
    /// nothing changed, and nothing is said changed here.
    /// </summary>
    [Test]
    public async Task TheApprovedSkills_AreTheOwners_AndOnlyAChangeIsSaid()
    {
        var owner = new StubHandler(request => request.Headers.IfNoneMatch.Count > 0
            ? new HttpResponseMessage(HttpStatusCode.NotModified)
            : WithTag(Json(new SkillListReply([Files("word-count", "print(1)")]))));
        var library = Library(owner);
        int changed = 0;
        library.Changed += () => changed++;

        await library.RefreshAsync(CancellationToken.None);
        await library.RefreshAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(library.Approved.Select(skill => skill.Name), Is.EqualTo(new[] { "word-count" }));
            Assert.That(changed, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// Two refreshes at once take turns, so the owner's older answer never lands after its newer one: the list is the
    /// last the owner sent, whichever reply was slower.
    /// </summary>
    [Test]
    public async Task TwoRefreshesAtOnce_EndOnTheOwnersLatestList()
    {
        var firstAsked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var firstMayAnswer = new ManualResetEventSlim();
        int asked = 0;
        var owner = new StubHandler(_ =>
        {
            if (Interlocked.Increment(ref asked) > 1) return Tagged(Json(new SkillListReply([Files("new-count", "")])));

            firstAsked.SetResult();
            firstMayAnswer.Wait(TimeSpan.FromSeconds(10));
            return Tagged(Json(new SkillListReply([Files("old-count", "")])));
        });
        var library = Library(owner);

        var slow = Task.Run(() => library.RefreshAsync(CancellationToken.None));
        await firstAsked.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var fast = library.RefreshAsync(CancellationToken.None);
        firstMayAnswer.Set();
        await Task.WhenAll(slow, fast);

        Assert.That(library.Approved.Select(skill => skill.Name), Is.EqualTo(new[] { "new-count" }));
    }

    /// <summary>
    /// A use runs the owner's snapshot of the version the chat kept, asked for by its hash, and the copy is gone once
    /// the use is done.
    /// </summary>
    [Test]
    public async Task AUse_RunsTheOwnersSnapshot_OfTheVersionKept_AndLeavesNoCopy()
    {
        var owner = new StubHandler(_ => Json(Files("line-count", "print(2)", hash: "abc123")));
        var library = Library(owner);
        var kept = new Dictionary<string, SkillDraftHash> { ["line-count"] = new("abc123") };
        string? copy = null;

        string ran = await library.UseAsync("line-count", kept, skill =>
        {
            copy = skill!.Folder;
            return File.ReadAllText(skill.Script);
        }, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo("print(2)"));
            Assert.That(owner.Requests.Single().Url, Does.EndWith("/v1/skills/line-count/snapshot?kept=abc123"));
            Assert.That(Directory.Exists(copy), Is.False);
        });
    }

    /// <summary>
    /// A decision goes to the owner with the hash it holds for; the owner's conflict is a changed draft, and a keep
    /// hands the chat the owner's hash.
    /// </summary>
    [Test]
    public async Task ADecision_GoesWithItsHash_AConflictIsChanged_AndAKeepHandsOverTheOwnersHash()
    {
        var owner = new StubHandler(request => request.Content!.ReadAsStringAsync().Result.Contains("approved")
            ? new HttpResponseMessage(HttpStatusCode.Conflict)
            : Json(new SkillDecidedReply(SkillDecisionStatus.Decided, "abc123")));
        var library = Library(owner);
        SkillDraftHash? kept = null;

        var approval = await library.ApproveAsync("line-count", "old-hash", CancellationToken.None);
        var keep = await library.KeepAsync("line-count", "abc123", hash => kept = hash, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(approval, Is.EqualTo(SkillDecisionStatus.Changed));
            Assert.That(owner.Requests[0].Body, Does.Contain("old-hash"));
            Assert.That(keep, Is.EqualTo(SkillDecisionStatus.Decided));
            Assert.That(kept, Is.EqualTo(new SkillDraftHash("abc123")));
        });
    }

    /// <summary>
    /// An owner that can't be reached refuses safely: a use is refused in words for the model, a draft isn't kept,
    /// and no skill is listed.
    /// </summary>
    [Test]
    public async Task AnUnreachableOwner_RefusesSafely()
    {
        var owner = new StubHandler(_ => throw new HttpRequestException("Connection refused"));
        var library = Library(owner);
        var empty = JsonDocument.Parse("{}").RootElement;
        var draft = new SkillDraft("line-count", "---\nname: line-count\n---\n", empty, "print(1)", empty);

        var refused = Assert.ThrowsAsync<SkillRefusedException>(() =>
            library.UseAsync("line-count", new Dictionary<string, SkillDraftHash>(), _ => "ran",
                CancellationToken.None));
        var drafted = await library.DraftAsync(draft, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain("can't be reached").And.Contain("Connection refused"));
            Assert.That(drafted.Succeeded, Is.False);
            Assert.That(drafted.Text, Does.Contain("can't be reached"));
            Assert.That(library.Approved, Is.Empty);
        });
    }

    /// <summary>The answer, tagged as the owner tags its approved list.</summary>
    private static HttpResponseMessage WithTag(HttpResponseMessage reply)
    {
        reply.Headers.ETag = new EntityTagHeaderValue("\"one\"");
        return reply;
    }

    /// <summary>The answer, with a tag of its own, as each version of the owner's list has.</summary>
    private static HttpResponseMessage Tagged(HttpResponseMessage reply)
    {
        reply.Headers.ETag = new EntityTagHeaderValue($"\"{Guid.NewGuid():N}\"");
        return reply;
    }
}
