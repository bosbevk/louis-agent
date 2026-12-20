using LouisAgent.Abstractions.Packs.Files;

namespace LouisAgent.Core.Tests.Sessions.Files;

/// <summary>A host that keeps no files refuses a file a tool hands it, and says there are no files here.</summary>
public class NoSessionFilesTests
{
    /// <summary>The refusal is "no files here", and the file is not found afterwards.</summary>
    [Test]
    public void AFileHandedOver_IsRefused_NoFilesHere_AndNothingIsKept()
    {
        var file = new SessionFile("gate-1", FileMediaType.Jpeg, new byte[] { 1, 2, 3 });

        ISessionFiles files = NoSessionFiles.Instance;

        var kept = files.TryKeep(file, out var why);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.False);
            Assert.That(why, Is.EqualTo(FileNotKept.NoFilesHere));
            Assert.That(NoSessionFiles.Instance.Find("gate-1"), Is.Null);
        });
    }
}
