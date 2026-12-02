using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Site.Content;
using LouisAgent.SiteApi;
using LouisAgent.SiteApi.Resumes;
using LouisAgent.Testing.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Site.Tests.Host;

/// <summary>
/// The CV is kept as a file on the API, so an edit in the admin shows at once. The embedded <c>cv.json</c> is the
/// starting copy and the fallback, and with nowhere to keep a file nothing is saved.
/// </summary>
public class ResumeStoreTests
{
    /// <summary>A folder of this test's own, gone when it ends.</summary>
    private static string NewFolder() =>
        Directory.CreateTempSubdirectory("louis-agent-cv-").FullName;

    /// <summary>With no saved file, the CV is the one the site was built with.</summary>
    [Test]
    public void WithNothingSaved_TheCvIsTheEmbeddedOne()
    {
        string folder = NewFolder();
        try
        {
            var store = new ResumeStore(folder);

            Assert.That(store.Read().Basics.Name, Is.EqualTo(Cv.Resume.Basics.Name));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>A saved CV is the one read from then on, by this store and the next one on the same folder.</summary>
    [Test]
    public void ASavedCv_IsReadBack()
    {
        string folder = NewFolder();
        try
        {
            var edited = Cv.Resume with { Basics = Cv.Resume.Basics with { Label = "Edited in the admin" } };

            new ResumeStore(folder).Save(edited);

            Assert.Multiple(() =>
            {
                Assert.That(new ResumeStore(folder).Read().Basics.Label, Is.EqualTo("Edited in the admin"));
                Assert.That(File.Exists(Path.Combine(folder, "cv.json")), Is.True);
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>With no folder set there is nowhere to save, and the CV stays the embedded one.</summary>
    [Test]
    public void WithNoFolder_TheStoreCantSave()
    {
        var store = new ResumeStore(folder: null);

        Assert.Multiple(() =>
        {
            Assert.That(store.CanSave, Is.False);
            Assert.That(store.Read().Basics.Name, Is.EqualTo(Cv.Resume.Basics.Name));
        });
    }

    /// <summary>The folder comes from the site's <c>Site:DataFolder</c>, none when it isn't set or is blank.</summary>
    [Test]
    public void TheFolder_ComesFromTheSetting()
    {
        var set = ResumeStore.From(Settings(("Site:DataFolder", "/data")));
        var blank = ResumeStore.From(Settings(("Site:DataFolder", "  ")));
        var unset = ResumeStore.From(Settings());

        Assert.Multiple(() =>
        {
            Assert.That(set.CanSave, Is.True);
            Assert.That(blank.CanSave, Is.False);
            Assert.That(unset.CanSave, Is.False);
        });
    }

    /// <summary>The site's section is recorded with its options type, as the store reads it.</summary>
    [Test]
    public void TheSitesSection_IsRecorded()
    {
        var agent = Settings();

        ResumeStore.From(agent);

        Assert.That(Sections.BoundIn(agent.Services),
            Is.EqualTo(new[] { new BoundSection(SiteOptions.Section, typeof(SiteOptions)) }));
    }

    /// <summary>A host's builder over a configuration holding only the settings given.</summary>
    private static LouisAgentBuilder Settings(params (string Key, string Value)[] settings) =>
        new(new ServiceCollection(), new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build());
}
