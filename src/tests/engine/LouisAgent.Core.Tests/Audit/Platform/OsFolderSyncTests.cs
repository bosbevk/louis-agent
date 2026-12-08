using LouisAgent.Core.Audit.Platform;
using NUnit.Framework.Constraints;

namespace LouisAgent.Core.Tests.Audit.Platform;

/// <summary>
/// The folder sync asks Linux to sync a folder, and refuses one it can't open, naming it; on any other OS it does
/// nothing, which the guarantee says.
/// </summary>
public class OsFolderSyncTests
{
    /// <summary>A real folder syncs on every OS.</summary>
    [Test]
    public void ARealFolder_Syncs()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("folder-sync-");
        try
        {
            Assert.That(() => new OsFolderSync().Sync(folder.FullName), Throws.Nothing);
        }
        finally
        {
            folder.Delete();
        }
    }

    /// <summary>A missing folder is refused on Linux, naming it, and passed over where nothing syncs.</summary>
    [Test]
    public void AMissingFolder_IsRefusedOnLinux_AndPassedOverElsewhere()
    {
        string missing = Path.Combine(Path.GetTempPath(), $"folder-sync-{Guid.NewGuid():N}");
        IResolveConstraint expected = OperatingSystem.IsLinux()
            ? Throws.InstanceOf<IOException>().With.Message.Contain(missing)
            : Throws.Nothing;

        Assert.That(() => new OsFolderSync().Sync(missing), expected);
    }
}
