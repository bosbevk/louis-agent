using LouisAgent.Orchestrator.Startup;
using LouisAgent.Testing;

namespace LouisAgent.Orchestrator.IntegrationTests;

/// <summary>
/// Root writes its records in the state folder, so a link already in it, from a time the runner could write there,
/// stops the start, named: root would write through it to wherever it leads.
/// </summary>
[Category("Integration")]
public class StateFolderLinksTests
{
    /// <summary>This test's state folder, made fresh and removed after.</summary>
    private string _state = null!;

    /// <summary>A fresh state folder for each test.</summary>
    [SetUp]
    public void SetUp()
    {
        _state = Path.Combine(Path.GetTempPath(), $"state-links-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_state, "records"));
    }

    /// <summary>Removes the folder, a link in it without what it leads to.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_state, recursive: true);

    /// <summary>A folder of plain files and folders lets the start go on.</summary>
    [Test]
    public void AFolderWithNoLink_LetsTheStartGoOn()
    {
        File.WriteAllText(Path.Combine(_state, "records", "processed.txt"), "one\n");

        Assert.That(() => StateFolderGuard.CheckNoLinks(_state), Throws.Nothing);
    }

    /// <summary>A link anywhere in it, deep down too, stops the start, naming it.</summary>
    [Test]
    public void ALinkInIt_StopsTheStart_NamingTheLink()
    {
        string link = Path.Combine(_state, "records", "decisions.jsonl");
        Link(link, Path.GetTempPath());

        Assert.That(() => StateFolderGuard.CheckNoLinks(_state),
            Throws.InvalidOperationException.With.Message.Contains(link));
    }

    /// <summary>Makes the link, or skips the test where this machine can't.</summary>
    private static void Link(string link, string target)
    {
        bool made;
        try
        {
            Directory.CreateSymbolicLink(link, target);
            made = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            made = false;
        }

        Outside.Tool(made, "This machine can't make a symbolic link (Windows needs Developer Mode for one)");
    }
}
