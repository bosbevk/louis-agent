using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Sessions.Files;
using LouisAgent.Core.Web;

namespace LouisAgent.Core.Tests.Sessions.Files;

/// <summary>
/// A pack's tool finds this turn's files through its pack context. The host sets them for the turn, as it sets the
/// text attachments, and the one context every session shares reads what is set when a tool asks.
/// </summary>
public class TurnSessionFilesTests
{
    /// <summary>The files a host keeps, as a dictionary: what the context should hand on, and nothing more.</summary>
    private sealed class KeptFiles(params SessionFile[] files) : ISessionFiles
    {
        private readonly Dictionary<string, SessionFile> _files = files.ToDictionary(file => file.Name);

        /// <summary>The file by its name, or none.</summary>
        public SessionFile? Find(string name) => _files.GetValueOrDefault(name);

        /// <summary>Lets the file go.</summary>
        public void Forget(string name) => _files.Remove(name);

        /// <summary>Keeps the file, with no limit.</summary>
        public bool TryKeep(SessionFile file, out FileNotKept? why)
        {
            _files[file.Name] = file;
            why = null;
            return true;
        }
    }

    /// <summary>The context a host builds once and hands every pack.</summary>
    private static IPackContext Context()
    {
        var options = new AgentOptions();
        var limits = new EngineLimits();
        return new ToolsetContext(options, WebAccess.Create(options, null, limits.Web), limits);
    }

    /// <summary>A file of a few bytes.</summary>
    private static SessionFile File(string name, FileMediaType kind) => new(name, kind, new byte[] { 1, 2, 3 });

    /// <summary>Inside a turn whose host set two files, the context finds each, and nothing for another name.</summary>
    [Test]
    public void InATurnWithTwoFiles_TheContextFindsEach_AndNothingElse()
    {
        var context = Context();
        var photo = File("account.jpg", FileMediaType.Jpeg);
        var pdf = File("account.pdf", FileMediaType.Pdf);

        using var _ = SessionFiles.Use(new KeptFiles(photo, pdf));

        Assert.Multiple(() =>
        {
            Assert.That(context.Files.Find("account.jpg"), Is.SameAs(photo));
            Assert.That(context.Files.Find("account.pdf"), Is.SameAs(pdf));
            Assert.That(context.Files.Find("other.png"), Is.Null);
        });
    }

    /// <summary>A file the tool told it to forget is no longer found.</summary>
    [Test]
    public void AFileItWasToldToForget_IsNoLongerFound()
    {
        var context = Context();

        using var _ = SessionFiles.Use(new KeptFiles(File("account.jpg", FileMediaType.Jpeg)));
        context.Files.Forget("account.jpg");

        Assert.That(context.Files.Find("account.jpg"), Is.Null);
    }

    /// <summary>Outside a turn there are no files, and a forget is no error.</summary>
    [Test]
    public void OutsideATurn_ThereAreNoFiles()
    {
        var context = Context();

        Assert.Multiple(() =>
        {
            Assert.That(context.Files.Find("account.jpg"), Is.Null);
            Assert.DoesNotThrow(() => context.Files.Forget("account.jpg"));
        });
    }

    /// <summary>A file a tool hands over is kept in this turn's files, and in no other chat's.</summary>
    [Test]
    public void AFileAToolHandsOver_IsKeptInThisTurnsFiles_AndNoOthers()
    {
        var context = Context();
        var thisChat = new KeptFiles();
        var otherChat = new KeptFiles();
        var picture = File("gate-1", FileMediaType.Jpeg);

        bool kept;
        FileNotKept? why;
        using (SessionFiles.Use(thisChat)) kept = context.Files.TryKeep(picture, out why);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.True);
            Assert.That(why, Is.Null);
            Assert.That(thisChat.Find("gate-1"), Is.SameAs(picture));
            Assert.That(otherChat.Find("gate-1"), Is.Null);
        });
    }

    /// <summary>Outside a turn there are no files to keep into, and the answer says so.</summary>
    [Test]
    public void OutsideATurn_AFileIsNotKept_ForThereAreNoFilesHere()
    {
        var context = Context();

        var kept = context.Files.TryKeep(File("gate-1", FileMediaType.Jpeg), out var why);

        Assert.Multiple(() =>
        {
            Assert.That(kept, Is.False);
            Assert.That(why?.Reason, Is.EqualTo(FileNotKeptReason.NoFilesHere));
        });
    }

    /// <summary>When the turn ends, its files go with it.</summary>
    [Test]
    public void WhenTheTurnEnds_ItsFilesGoWithIt()
    {
        var context = Context();

        using (SessionFiles.Use(new KeptFiles(File("account.jpg", FileMediaType.Jpeg))))
        {
        }

        Assert.That(context.Files.Find("account.jpg"), Is.Null);
    }
}
