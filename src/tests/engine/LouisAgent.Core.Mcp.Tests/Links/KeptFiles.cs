using System.Collections.Concurrent;
using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Packs.Files;

namespace LouisAgent.Core.Mcp.Tests.Links;

/// <summary>
/// A chat's files as the API keeps them: under a name, a file no larger than one may be, and all of them no more than a
/// chat may keep, a file of the same name replacing the one before.
/// </summary>
/// <remarks>A Fake (Meszaros's test doubles), refusing as the API's store does, with the same two numbers.</remarks>
/// <param name="fileBytes">The most one file may be.</param>
/// <param name="chatBytes">The most a chat's files may come to.</param>
internal sealed class KeptFiles(long fileBytes = 10 * ByteSize.Megabyte, long chatBytes = 20 * ByteSize.Megabyte)
    : ISessionFiles
{
    private readonly ConcurrentDictionary<string, SessionFile> _files = new(StringComparer.Ordinal);

    /// <summary>The files kept, by their names.</summary>
    public IReadOnlyDictionary<string, SessionFile> Files => _files;

    /// <inheritdoc />
    public SessionFile? Find(string name) => _files.GetValueOrDefault(name);

    /// <inheritdoc />
    public void Forget(string name) => _files.TryRemove(name, out _);

    /// <inheritdoc />
    public bool TryKeep(SessionFile file, out FileNotKept? why)
    {
        why = FindRefusal(file);
        if (why is not null) return false;

        _files[file.Name] = file;
        return true;
    }

    /// <summary>Why this file can't be kept, or nothing when it can.</summary>
    private FileNotKept? FindRefusal(SessionFile file)
    {
        if (file.Bytes.Length > fileBytes)
            return new FileNotKept(FileNotKeptReason.TooLarge, file.Bytes.Length, fileBytes);

        long total = _files.Values.Where(kept => kept.Name != file.Name).Sum(kept => (long)kept.Bytes.Length)
                     + file.Bytes.Length;
        return total > chatBytes ? new FileNotKept(FileNotKeptReason.ChatFull, total, chatBytes) : null;
    }
}
