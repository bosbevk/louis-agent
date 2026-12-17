using System.Net.Http.Json;
using System.Text.Json;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Core.Config.Limits;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Skills.Library;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.IntegrationTests.Endpoints.Skills;

/// <summary>
/// The owner runs a draft's example for another host, so it tells that host when the script was cut off and nobody
/// knows how far it got.
/// </summary>
[Category("Integration")]
public class CutOffDraftTests
{
    private const string Key = "owner-key";

    private static readonly JsonElement Empty = JsonDocument.Parse("{}").RootElement;

    private string _skills = "";

    /// <summary>A skills folder of the test's own, where there is a bash to run a script with.</summary>
    [SetUp]
    public void MakeTheSkillsFolder()
    {
        Outside.Tool(BashRunner.FindBash(null) is not null, "bash is not installed");
        _skills = Directory.CreateTempSubdirectory("cut-off-draft-").FullName;
    }

    /// <summary>The folder goes with the test.</summary>
    [TearDown]
    public void RemoveTheSkillsFolder()
    {
        if (Directory.Exists(_skills)) Directory.Delete(_skills, recursive: true);
    }

    /// <summary>
    /// A script stopped at its limit is told as unknown; one that failed had ended by itself, so it isn't.
    /// </summary>
    [TestCase("sleep 30", "was stopped", true)]
    [TestCase("echo wrong; exit 3", "wrong", false)]
    public async Task ADraft_IsToldAsUnknown_OnlyWhenItsScriptWasCutOff(string script, string why, bool unknown)
    {
        var limits = new EngineLimits { Host = { SkillScriptTimeout = TimeSpan.FromSeconds(5) } };
        await using var app = ApiTestHost.Build(apiKey: Key, skillsFolder: _skills, limits: limits);
        await app.StartAsync();
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("x-api-key", Key);

        using var reply = await client.PostAsJsonAsync("/v1/skills/drafts", DraftOf(script));
        var drafted = (await reply.Content.ReadFromJsonAsync<SkillDraftedReply>(SessionJson.SnakeCase))!;

        Assert.Multiple(() =>
        {
            Assert.That(drafted.Succeeded, Is.False);
            Assert.That(drafted.Text, Does.Contain(why));
            Assert.That(drafted.OutcomeUnknown, Is.EqualTo(unknown));
        });
    }

    /// <summary>A draft of a bash skill that takes nothing and runs this script.</summary>
    private static SkillDraftRequest DraftOf(string script)
    {
        var parameters = JsonDocument.Parse("""{ "type": "object", "properties": {} }""").RootElement;
        return new SkillDraftRequest("wait-a-while",
            "---\nname: wait-a-while\ndescription: Waits.\nmetadata:\n  script: scripts/run.sh\n---\n# Wait\n",
            parameters, $"{script}\n", Empty);
    }
}
