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

    /// <summary>
    /// A folder link that leads back up to the state folder is named and the check ends, since the walk never goes
    /// into a link; nothing under it is named, as nothing under it is gone through.
    /// </summary>
    [Test]
    public void AFolderLinkBackUp_IsNamed_AndNeverGoneInto()
    {
        string link = Path.Combine(_state, "records", "loop");
        Link(link, _state);

        var check = Task.Run(() => StateFolderGuard.CheckNoLinks(_state));
        bool ended = Task.WaitAny([check], TimeSpan.FromSeconds(10)) == 0;

        Assert.Multiple(() =>
        {
            Assert.That(ended, Is.True, "the check ends");
            var error = check.Exception?.InnerException;
            Assert.That(error, Is.InstanceOf<InvalidOperationException>());
            Assert.That(error?.Message, Does.Contain(link).And.Not.Contain(Path.Combine(link, "records")));
        });
    }

    /// <summary>
    /// A folder link two folders down, to a folder outside, is named, and what it leads to isn't walked.
    /// </summary>
    [Test]
    public void AFolderLinkDeepDown_IsNamed_AndWhatItLeadsToIsntWalked()
    {
        string outside = Path.Combine(Path.GetTempPath(), $"state-outside-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(outside, "inner"));
        string deep = Path.Combine(_state, "records", "day");
        Directory.CreateDirectory(deep);
        string link = Path.Combine(deep, "elsewhere");

        try
        {
            Link(link, outside);
            Link(Path.Combine(outside, "inner", "another"), outside);

            Assert.That(() => StateFolderGuard.CheckNoLinks(_state),
                Throws.InvalidOperationException.With.Message.Contains(link)
                    .And.Message.Not.Contains("another"));
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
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
            made = OperatingSystem.IsWindows() && MakeJunction(link, target);
        }

        Outside.Tool(made, "This machine can make neither a symbolic link nor a junction");
    }

    /// <summary>A junction, the folder link Windows makes without Developer Mode.</summary>
    private static bool MakeJunction(string link, string target)
    {
        var start = new System.Diagnostics.ProcessStartInfo("cmd") { RedirectStandardOutput = true };
        foreach (string arg in new[] { "/c", "mklink", "/J", link, target }) start.ArgumentList.Add(arg);
        using var process = System.Diagnostics.Process.Start(start)!;
        process.WaitForExit();
        return process.ExitCode == 0;
    }
}
