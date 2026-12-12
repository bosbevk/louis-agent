using System.Text.Json;
using LouisAgent.SiteNow.Reading.Planning;

namespace LouisAgent.SiteNow.Tests.Reading.Planning;

public class PlanningRepoTests
{
    /// <summary>The committed public file must be readable without any private project data.</summary>
    [Test]
    public void PublishedFile_ContainsRecognizedWorkAndMilestones()
    {
        string path = Path.Combine(TestContext.CurrentContext.TestDirectory, "public-work.json");
        var rows = JsonSerializer.Deserialize<PlanningRow[]>(File.ReadAllText(path));
        var copy = PlanningFeed.Read(rows);
        Assert.Multiple(() =>
        {
            Assert.That(copy.Work, Is.Not.Empty);
            Assert.That(copy.Milestones, Is.Not.Empty);
            Assert.That(copy.Work.All(item => !item.Id.Text.StartsWith('N')), Is.True);
        });
    }

    [Test]
    public async Task OnePublicRead_SuppliesWorkAndMilestones()
    {
        var fake = new FakePlanning();
        using var client = fake.Client();
        var copy = await new PlanningRepo(client).ReadAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(fake.Rounds, Is.EqualTo(1));
            Assert.That(copy.Work, Has.Count.EqualTo(6));
            Assert.That(copy.Milestones[0].Name, Is.EqualTo("The engine and the API"));
            Assert.That(copy.Milestones[0].WorkIds, Has.Count.EqualTo(3));
        });
    }

    [TestCase("[]")]
    [TestCase("null")]
    [TestCase("[{}]")]
    [TestCase("invalid")]
    public void BadFeed_IsRejected(string json) =>
        Assert.Catch<JsonException>(() => PlanningFeed.Read(JsonSerializer.Deserialize<PlanningRow[]>(json)));

    [Test]
    public void UnknownProjectId_IsRejected() =>
        Assert.Throws<JsonException>(() =>
            PlanningFeed.Read([new PlanningRow("N2", "Camera", "In progress", "Feature")]));

    [Test]
    public void Progress_UsesTheShortNote() =>
        Assert.That(NowDetailReader.Read("Now, one  step"), Is.EqualTo("one step"));
}
