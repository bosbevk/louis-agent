using LouisAgent.Testing.Containers;

namespace LouisAgent.Core.Tests.Testing.Containers;

/// <summary>
/// A compose service's settings are read from that service's own block, so a test that names one the file hasn't is
/// told so, rather than given another service's settings.
/// </summary>
public class ContainerSettingsTests
{
    /// <summary>Two services, each with its own environment block.</summary>
    private const string Compose = """
                                   services:
                                     api:
                                       environment:
                                         Api__ApiKey: one
                                     site:
                                       environment:
                                         Site__DataFolder: two
                                   """;

    /// <summary>A service the file names gives its own block's keys.</summary>
    [Test]
    public void AServiceTheFileNames_GivesItsOwnKeys()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, Compose);

            var settings = ContainerSettings.OfComposeService(file, "site");

            Assert.That(settings.Select(setting => setting.Key), Is.EqualTo(new[] { "Site:DataFolder" }));
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>A service the file hasn't is refused by name, never read as the first service in the file.</summary>
    [Test]
    public void AServiceTheFileHasNot_IsRefusedByName()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, Compose);

            var missing = Assert.Throws<InvalidOperationException>(() =>
                ContainerSettings.OfComposeService(file, "worker"));

            Assert.That(missing.Message, Does.Contain("worker"));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
