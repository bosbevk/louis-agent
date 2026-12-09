using LouisAgent.Choices;
using System.Reflection;
using LouisAgent.Abstractions.Prompts;
using LouisAgent.Core.Prompting;
using LouisAgent.Identities.Guide;
using Microsoft.AspNetCore.Components;
using LouisAgent.Site.Pages;

namespace LouisAgent.Site.Tests.Components.Guide;

/// <summary>
/// The guide knows the site it sits on (F109.4): its voice and its skills name every page, with the docs each was
/// written from, so a question about what a page says goes to its source and a new page can't be left out of the
/// guide's map.
/// </summary>
public class GuideKnowsTheSiteTests
{
    /// <summary>
    /// The guide's voice and its skills (F129: the docs map and the site's pages are read on demand), read the way the
    /// engine reads them: from the identity's embedded prompts.
    /// </summary>
    private static string WhatTheGuideReads()
    {
        var identity = new GuideIdentity();
        string folder = $"agents/{identity.Name}";
        var files = new[] { $"{folder}/voice.md" }.Concat(identity.Prompts.GetDirectoryContents($"{folder}/skills")
            .Select(skill => $"{folder}/skills/{skill.Name}/{PromptFileName.Skill.Wire()}"));
        return string.Join('\n', files.Select(path =>
        {
            using var reader = new StreamReader(identity.Prompts.GetFileInfo(path).CreateReadStream());
            return reader.ReadToEnd();
        }));
    }

    /// <summary>Every address of the site's pages is in the voice, as a backticked path.</summary>
    [Test]
    public void TheVoice_NamesEveryPageOfTheSite()
    {
        var addresses = typeof(HomePage).Assembly.GetTypes()
            .Where(type => type.Namespace?.StartsWith(typeof(HomePage).Namespace!) == true)
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
            .Select(route => $"`{route.Template}`").ToList();

        string voice = WhatTheGuideReads();

        Assert.That(addresses, Has.Count.GreaterThanOrEqualTo(9), "the pages were found");
        Assert.That(addresses.Where(address => !voice.Contains(address)), Is.Empty);
    }

    /// <summary>
    /// The guide sells what the site sells, in the same words (FX72): the hosted site with an agent, quoted on request
    /// as the site says (FX164), so the corner and the page can't quote two different offers.
    /// </summary>
    [TestCase("What we sell today")]
    [TestCase("Every quote is made on request.")]
    [TestCase("you name no price")]
    [TestCase("first Markdown files")]
    [TestCase("closed Docker container")]
    [TestCase("# Passing someone on to Louis")]
    [TestCase("never send twice")]
    public void TheVoice_SellsWhatTheSiteSells(string words)
    {
        Assert.That(WhatTheGuideReads(), Does.Contain(words));
    }

    /// <summary>
    /// An answer ends with no file path (FX77, Louis: "do not do this"), and names no doc, to a developer either
    /// (FX229): the chat's tool cards already show what was read, and the framework's site hands a developer the doc.
    /// </summary>
    [Test]
    public void TheVoice_NamesNoDoc_AndNoPath()
    {
        string voice = WhatTheGuideReads();

        Assert.Multiple(() =>
        {
            Assert.That(voice, Does.Contain("**Name no doc.**").And.Not.Contain("Name the doc, for a developer"));
            Assert.That(voice, Does.Contain("by its title or its path, anywhere in an answer"));
            Assert.That(voice, Does.Contain("Like a person talking, not a brochure."));
            Assert.That(voice, Does.Not.Contain("for the curious"));
        });
    }

    /// <summary>
    /// The guide answers from the docs, so the offer and Louis's address are in the doc the voice sends it to
    /// (Louis, 2026-11-08: "should be in the docs"), in the same words as the site.
    /// </summary>
    [TestCase("What the site sells, and how to reach Louis")]
    [TestCase("Every quote is made on request.")]
    [TestCase("no price is published")]
    [TestCase("first Markdown files")]
    [TestCase("louis.marais@live.com")]
    [TestCase("066 391 2470")]
    public void TheDocTheVoiceNames_HoldsTheOffer(string words)
    {
        string doc = File.ReadAllText(Path.Combine(TestPaths.RepoRoot,
            "src/docs/projects/LouisAgent.Site.md"));

        Assert.That(WhatTheGuideReads(), Does.Contain("src/docs/projects/LouisAgent.Site.md"));
        Assert.That(doc, Does.Contain(words));
    }

    /// <summary>
    /// The guide can explain the demos (F122, Louis: "make sure we have documentation on the demos, and the agent can
    /// explain them"): the voice sends it to the demo index and to the doc that explains each demo, and the doc says
    /// what each shows, how it was made and what it would mean for a business.
    /// </summary>
    [TestCase("**How it was made.**")]
    [TestCase("**For a business.**")]
    public void TheDemos_AreExplained_InTheDocTheVoiceNames(string words)
    {
        string doc = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/docs/demos.md"));

        Assert.That(WhatTheGuideReads(), Does.Contain("- `/demos`:").And.Contain("demos/louis-agent/docs/demos.md"));
        Assert.That(doc, Does.Contain(words));
    }
}
