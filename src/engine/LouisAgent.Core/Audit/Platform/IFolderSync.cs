namespace LouisAgent.Core.Audit.Platform;

/// <summary>Makes a folder's entries durable, so a file just made in it keeps its name through a power cut.</summary>
public interface IFolderSync
{
    /// <summary>Syncs the folder's entries to the disk, or throws when the OS can't.</summary>
    void Sync(string folder);
}
