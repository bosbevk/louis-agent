using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LouisAgent.Core.Audit.Platform;

namespace LouisAgent.Core.Audit.Files.Checkpoints;

/// <summary>Reads and durably replaces a versioned audit sidecar without rewriting the audit records.</summary>
internal static class AuditMetadata
{
    private const int CurrentVersion = 1;

    /// <summary>Reads a compatible, intact sidecar, with a distinction between missing and unreadable files.</summary>
    public static T? Read<T>(string folder, string name, bool requiredWhenPresent) where T : class
    {
        string path = Path.Combine(folder, name);
        var file = new FileInfo(path);
        if (file.LinkTarget is not null || (file.Exists && file.Attributes.HasFlag(FileAttributes.ReparsePoint)))
            throw new InvalidDataException($"An audit sidecar cannot be a link: {path}");
        if (!file.Exists) return null;
        try
        {
            var envelope = JsonSerializer.Deserialize<Envelope>(File.ReadAllBytes(path));
            if (envelope is { Version: CurrentVersion, Payload: not null } &&
                string.Equals(envelope.Checksum, Checksum(envelope.Payload), StringComparison.Ordinal) &&
                JsonSerializer.Deserialize<T>(envelope.Payload) is { } value) return value;
        }
        catch (JsonException) when (!requiredWhenPresent)
        {
            return null;
        }

        if (requiredWhenPresent) throw new InvalidDataException($"The audit sidecar cannot be verified: {path}");
        return null;
    }

    /// <summary>Flushes a replacement in the same directory, renames it, and syncs the directory entry.</summary>
    public static void Write<T>(string folder, string name, T value, IFolderSync folders)
    {
        string payload = JsonSerializer.Serialize(value);
        var envelope = new Envelope(CurrentVersion, payload, Checksum(payload));
        string temp = Path.Combine(folder, $".{name}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, envelope);
                file.Flush(flushToDisk: true);
            }

            File.Move(temp, Path.Combine(folder, name), overwrite: true);
            folders.Sync(folder);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    /// <summary>Detects damaged metadata without making this sidecar an independent trust anchor.</summary>
    private static string Checksum(string payload) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));

    /// <summary>The format version and checksum travel with the sidecar's data.</summary>
    private sealed record Envelope(int Version, string Payload, string Checksum);
}
