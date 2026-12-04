using System.Text.Json.Serialization;

namespace LouisAgent.Testing.Secrets.StandIns;

/// <summary>
/// One of a container's mounts as <c>docker inspect</c> shows it: its type, the host path it shows, and for a
/// volume its name and driver, keys a bind or a tmpfs mount doesn't carry at all.
/// </summary>
public sealed record StandInMount(string Type, string Source)
{
    /// <summary>The volume's name, for a volume mount.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    /// <summary>The volume's driver, for a volume mount.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Driver { get; init; }

    /// <summary>A mount of the named volume, which Docker shows under its own volumes folder.</summary>
    public static StandInMount Of(string volume, string driver = "local") =>
        new("volume", StandInVolume.DockersFolder(volume)) { Name = volume, Driver = driver };
}
