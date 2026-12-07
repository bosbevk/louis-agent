using LouisAgent.Core.Audit.Platform;

namespace LouisAgent.Core.Tests.Audit.Files;

/// <summary>
/// A folder sync that writes down each folder it was asked to sync, with how many audit lines the folder held at
/// that moment, so a test can tell the order of a write and its sync; it can be made to fail as the OS would.
/// </summary>
internal sealed class RecordingFolderSync : IFolderSync
{
    /// <summary>Each sync, in order: the folder, and the whole lines its audit files held then.</summary>
    public List<(string Folder, int Lines)> Syncs { get; } = [];

    /// <summary>Whether the next sync throws, as an OS that can't sync the folder would.</summary>
    public bool Fails { get; set; }

    /// <summary>Writes the sync down, or throws when told to.</summary>
    public void Sync(string folder)
    {
        if (Fails) throw new IOException("the disk refused the sync");

        int lines = Directory.EnumerateFiles(folder, "audit-*.jsonl")
            .Sum(file => File.ReadAllBytes(file).Count(character => character == (byte)'\n'));
        Syncs.Add((folder, lines));
    }
}
