using LouisAgent.Core.Hosting.Builder.ProgramFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Core.Tests.Hosting.Builder.ProgramFiles;

/// <summary>
/// A console host started outside its program's folder finds no appsettings.json there, and stops at once, naming the
/// folder and where to start, rather than failing later on a missing key.
/// </summary>
public class AppSettingsFileTests
{
    private string _folder = null!;

    /// <summary>A folder of the test's own, empty.</summary>
    [SetUp]
    public void SetUp() => _folder = Directory.CreateTempSubdirectory("program-").FullName;

    /// <summary>The test's folder gone.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    /// <summary>A folder with no appsettings.json stops the host, naming the folder and the file.</summary>
    [Test]
    public void AFolderWithoutTheFile_StopsTheHost_NamingIt() =>
        Assert.That(() => AppSettingsFile.Require(new StartedIn(_folder)),
            Throws.InvalidOperationException.With.Message.Contains(_folder).And.Message.Contains("appsettings.json"));

    /// <summary>The program's own folder, which holds the file, goes on.</summary>
    [Test]
    public void TheProgramsFolder_GoesOn()
    {
        File.WriteAllText(Path.Combine(_folder, "appsettings.json"), "{}");

        Assert.That(() => AppSettingsFile.Require(new StartedIn(_folder)), Throws.Nothing);
    }

    /// <summary>A host's environment that started in the folder given.</summary>
    private sealed class StartedIn(string folder) : IHostEnvironment
    {
        /// <summary>The folder it started in.</summary>
        public string ContentRootPath { get; set; } = folder;

        /// <summary>Its environment, Development, as a local run's is.</summary>
        public string EnvironmentName { get; set; } = Environments.Development;

        /// <summary>The program's name.</summary>
        public string ApplicationName { get; set; } = "program";

        /// <summary>No files are read through it.</summary>
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
