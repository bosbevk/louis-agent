namespace LouisAgent.Abstractions.Packs.Files;

/// <summary>What a chat answers when it won't keep a file: the reason, and the two numbers a tool can tell a person.</summary>
/// <param name="Reason">Which check refused it.</param>
/// <param name="Bytes">What was asked: the file's size, or what the chat's files would have come to. Zero when no files are kept.</param>
/// <param name="Limit">What the host allows for that: a file's size or a chat's total. Zero when no files are kept.</param>
public sealed record FileNotKept(FileNotKeptReason Reason, long Bytes, long Limit)
{
    /// <summary>The answer of a host that keeps no files.</summary>
    public static FileNotKept NoFilesHere { get; } = new(FileNotKeptReason.NoFilesHere, 0, 0);
}
