using LouisAgent.Identities.Guide;

namespace LouisAgent.Site.Tests.Guide;

/// <summary>
/// The guide in the site's corner is called what it is (F124, Louis's pick 3B): <c>louis-agent-guide</c>, its voice
/// under that name, and the three packs it answers with.
/// </summary>
public class GuideIdentityTests
{
    /// <summary>Its name, where its voice is, and that the voice is there.</summary>
    [Test]
    public void TheGuide_IsCalledTheGuide_AndFindsItsVoice()
    {
        var guide = new GuideIdentity();

        Assert.Multiple(() =>
        {
            Assert.That(guide.Name, Is.EqualTo("louis-agent-guide"));
            Assert.That(guide.DefaultVoice, Is.EqualTo("louis-agent-guide/voice"));
            Assert.That(guide.Prompts.GetFileInfo("agents/louis-agent-guide/voice.md").Exists, Is.True);
            Assert.That(guide.Packs, Is.EqualTo(new[] { "docs", "leads", "site" }));
        });
    }

    /// <summary>
    /// A small local model reads a voice of its own, half the base's words at most, since more rules make a small model
    /// follow fewer; it keeps every one of the eight Nevers all the same.
    /// </summary>
    [Test]
    public void ASmallModel_ReadsAShorterVoice_WithTheSameNevers()
    {
        string full = Read("voice.md"), small = Read("voice.qwen3.5.md");
        string[] nevers =
        [
            "Never say or suggest you are a person", "Never add to his story", "Never invent a feature",
            "Never name a price", "Never send a lead they didn't agree to", "Never send anyone to a page",
            "Never ask for a name, a number or an address", "Never call `AskAgent` on any page but"
        ];

        Assert.Multiple(() =>
        {
            Assert.That(Words(small), Is.GreaterThan(0).And.LessThanOrEqualTo(Words(full) / 2));
            Assert.That(nevers.Where(never => !small.Contains(never)), Is.Empty);
        });
    }

    /// <summary>A file of the guide's voice folder, as text; empty when it isn't there.</summary>
    private static string Read(string name)
    {
        var file = new GuideIdentity().Prompts.GetFileInfo($"agents/louis-agent-guide/{name}");
        if (!file.Exists) return "";

        using var reader = new StreamReader(file.CreateReadStream());
        return reader.ReadToEnd();
    }

    /// <summary>How many words a text holds.</summary>
    private static int Words(string text) =>
        text.Split((char[])[' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Length;
}
