using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LouisAgent.Api.Testing;
using LouisAgent.Choices;
using LouisAgent.Core.Agent;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Replies.Skills.Library;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Tests.Endpoints.Skills;

/// <summary>
/// The skills routes, through which every other host reaches the skills this API owns: the approved list with its
/// tag, a draft read with its hash, a decision held to the version its hash names, a snapshot of the version a chat
/// may run, and none of it without the agent's key.
/// </summary>
public class SkillHandlersTests
{
    /// <summary>The API's key.</summary>
    private const string Key = "test-key";

    /// <summary>A skill folder with a name of its own in the API's skills folder, approved or a draft.</summary>
    private static string Skill(WebApplication app, bool draft)
    {
        string name = $"count-{Guid.NewGuid():N}"[..20];
        string skills = app.Services.GetRequiredService<AgentEngine>().SkillsDirectory!;
        string folder = draft ? Path.Combine(skills, "drafts", name) : Path.Combine(skills, name);
        Directory.CreateDirectory(Path.Combine(folder, "scripts"));
        string skillFile = $"""
                            ---
                            name: {name}
                            description: Counts lines.
                            metadata:
                              script: scripts/run.py
                            ---
                            Give it a text.

                            """;
        File.WriteAllText(Path.Combine(folder, "SKILL.md"), skillFile);
        File.WriteAllText(Path.Combine(folder, "parameters.schema.json"), """{ "type": "object", "properties": {} }""");
        File.WriteAllText(Path.Combine(folder, "scripts", "run.py"), "print(1)");
        return name;
    }

    /// <summary>The API, started, its client holding the key.</summary>
    private static async Task<(WebApplication App, HttpClient Client)> StartAsync()
    {
        var app = ApiTestHost.Build(apiKey: Key);
        await app.StartAsync();
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("x-api-key", Key);
        return (app, client);
    }

    /// <summary>The reply's body, read as this record.</summary>
    private static async Task<T> BodyAsync<T>(HttpResponseMessage reply) =>
        (await reply.Content.ReadFromJsonAsync<T>(SessionJson.SnakeCase))!;

    /// <summary>
    /// The approved skills come whole, with a tag; asked again with that tag, nothing has changed and nothing is sent.
    /// </summary>
    [Test]
    public async Task TheApprovedSkills_ComeWhole_WithATag_AndTheSameTagGetsNotModified()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;
        string name = Skill(app, draft: false);
        await client.PostAsync("/v1/skills/reload", null);

        using var listed = await client.GetAsync("/v1/skills");
        var list = await BodyAsync<SkillListReply>(listed);
        var tag = listed.Headers.ETag;
        using var again = new HttpRequestMessage(HttpMethod.Get, "/v1/skills");
        again.Headers.IfNoneMatch.Add(tag!);
        using var unchanged = await client.SendAsync(again);

        Assert.Multiple(() =>
        {
            Assert.That(listed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(tag, Is.Not.Null);
            var skill = list.Skills.Single(s => s.Name == name);
            Assert.That(skill.Files.Select(f => f.Path), Is.SupersetOf(new[] { "SKILL.md", "scripts/run.py" }));
            Assert.That(Encoding.UTF8.GetString(skill.Files.Single(f => f.Path == "scripts/run.py").Bytes),
                Is.EqualTo("print(1)"));
            Assert.That(unchanged.StatusCode, Is.EqualTo(HttpStatusCode.NotModified));
        });
    }

    /// <summary>
    /// A draft is read with the hash of that version; a decision on that hash after the draft changed is a conflict,
    /// and the draft still waits, while one on the hash of the version waiting is taken.
    /// </summary>
    [Test]
    public async Task ADecisionOnAStaleHash_IsAConflict_AndOneOnTheHashWaiting_IsTaken()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;
        string name = Skill(app, draft: true);
        string skills = app.Services.GetRequiredService<AgentEngine>().SkillsDirectory!;

        var shown = await BodyAsync<SkillFilesReply>(await client.GetAsync($"/v1/skills/drafts/{name}"));
        File.AppendAllText(Path.Combine(skills, "drafts", name, "SKILL.md"), "More.");
        var approve = new SkillDecisionRequest(SkillDecision.Approved.Wire()) { Hash = shown.Hash };
        using var stale = await client.PostAsJsonAsync($"/v1/skills/drafts/{name}/decide", approve);
        bool stillWaits = Directory.Exists(Path.Combine(skills, "drafts", name));
        var waiting = await BodyAsync<SkillFilesReply>(await client.GetAsync($"/v1/skills/drafts/{name}"));
        var approveWaiting = approve with { Hash = waiting.Hash };
        using var taken = await client.PostAsJsonAsync($"/v1/skills/drafts/{name}/decide", approveWaiting);

        Assert.Multiple(() =>
        {
            Assert.That(shown.Hash, Is.Not.Null.And.Not.EqualTo(waiting.Hash));
            Assert.That(stale.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(stillWaits, Is.True);
            Assert.That(taken.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(Directory.Exists(Path.Combine(skills, name)), Is.True);
        });
    }

    /// <summary>
    /// A chat's kept draft is served as a snapshot of the version it kept, with that hash; once the draft changed,
    /// there is none for that hash, so another version can never run under it.
    /// </summary>
    [Test]
    public async Task ASnapshot_IsTheVersionKept_AndNoneOnceItChanged()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;
        string name = Skill(app, draft: true);
        string skills = app.Services.GetRequiredService<AgentEngine>().SkillsDirectory!;
        var kept = await BodyAsync<SkillFilesReply>(await client.GetAsync($"/v1/skills/drafts/{name}"));

        using var served = await client.GetAsync($"/v1/skills/{name}/snapshot?kept={kept.Hash}");
        var snapshot = await BodyAsync<SkillFilesReply>(served);
        File.WriteAllText(Path.Combine(skills, "drafts", name, "scripts", "run.py"), "print(2)");
        using var gone = await client.GetAsync($"/v1/skills/{name}/snapshot?kept={kept.Hash}");

        Assert.Multiple(() =>
        {
            Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(snapshot.Hash, Is.EqualTo(kept.Hash));
            Assert.That(gone.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    /// <summary>A draft the owner refuses before it runs anything comes back refused, in words for the model.</summary>
    [Test]
    public async Task ADraftTheOwnerRefuses_ComesBackRefused()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;
        var empty = JsonDocument.Parse("{}").RootElement;
        var draft = new SkillDraftRequest("Not A Name", "---\nname: x\n---\n", empty, "print(1)", empty);

        using var reply = await client.PostAsJsonAsync("/v1/skills/drafts", draft);
        var drafted = await BodyAsync<SkillDraftedReply>(reply);

        Assert.Multiple(() =>
        {
            Assert.That(reply.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(drafted.Succeeded, Is.False);
            Assert.That(drafted.Text, Is.Not.Empty);
        });
    }

    /// <summary>Without the agent's key, every skills route is refused.</summary>
    [TestCase("GET", "/v1/skills")]
    [TestCase("GET", "/v1/skills/drafts")]
    [TestCase("POST", "/v1/skills/reload")]
    [TestCase("POST", "/v1/skills/drafts/line-count/decide")]
    [TestCase("GET", "/v1/skills/line-count/snapshot")]
    public async Task AStrangerWithoutTheKey_IsRefused(string method, string path)
    {
        var app = ApiTestHost.Build(apiKey: Key);
        await app.StartAsync();
        await using var _ = app;
        using var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = new StringContent("{}", MediaTypeHeaderValue.Parse("application/json"))
        };

        using var reply = await app.GetTestClient().SendAsync(request);

        Assert.That(reply.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>
    /// A seed upgrade adds the seed's skills the folder lacks, and they are approved at once; one naming a version the
    /// seed isn't is refused, and adds nothing.
    /// </summary>
    [Test]
    public async Task ASeedUpgrade_AddsTheSeedsSkills_AndAnotherVersionIsRefused()
    {
        // A folder of its own, planted at start with version 2 of a seed that holds no skill yet.
        string seed = Directory.CreateTempSubdirectory("api-seed-").FullName;
        string skills = Directory.CreateTempSubdirectory("api-seeded-skills-").FullName;
        File.WriteAllText(Path.Combine(seed, ".seed"), "2\n");
        var app = ApiTestHost.Build(apiKey: Key, skillsSeed: seed, skillsFolder: skills);
        await app.StartAsync();
        await using var _ = app;
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("x-api-key", Key);

        // Version 3 of the seed adds a skill.
        string name = $"seeded-{Guid.NewGuid():N}"[..20];
        Directory.CreateDirectory(Path.Combine(seed, name, "scripts"));
        File.WriteAllText(Path.Combine(seed, name, "SKILL.md"),
            $"---\nname: {name}\ndescription: Counts.\nmetadata:\n  script: scripts/run.py\n---\n# Count\n");
        File.WriteAllText(Path.Combine(seed, name, "parameters.schema.json"),
            """{ "type": "object", "properties": {} }""");
        File.WriteAllText(Path.Combine(seed, name, "scripts", "run.py"), "print(1)");
        File.WriteAllText(Path.Combine(seed, ".seed"), "3\n");

        using var older = await client.PostAsJsonAsync("/v1/skills/seed", new SkillSeedRequest(2));
        using var upgraded = await client.PostAsJsonAsync("/v1/skills/seed", new SkillSeedRequest(3));
        using var listed = await client.GetAsync("/v1/skills");

        Assert.Multiple(async () =>
        {
            Assert.That(older.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(upgraded.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await BodyAsync<SkillSeededReply>(upgraded)).Added, Is.EqualTo(new[] { name }));
            Assert.That((await BodyAsync<SkillListReply>(listed)).Skills.Select(skill => skill.Name),
                Does.Contain(name));
        });
        Directory.Delete(seed, recursive: true);
        Directory.Delete(skills, recursive: true);
    }
}
