namespace LouisAgent.Abstractions.Packs.Files;

/// <summary>Why a chat would not keep a file a tool handed it.</summary>
public enum FileNotKeptReason
{
    /// <summary>This host keeps no files at all.</summary>
    NoFilesHere,

    /// <summary>The file is bigger than the host allows one file to be.</summary>
    TooLarge,

    /// <summary>The file would take the chat's files past what the host allows a chat.</summary>
    ChatFull
}
