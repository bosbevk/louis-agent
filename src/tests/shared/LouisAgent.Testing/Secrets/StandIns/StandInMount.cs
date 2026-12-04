namespace LouisAgent.Testing.Secrets.StandIns;

/// <summary>
/// One of a container's mounts as <c>docker inspect</c> shows it: its type, the host path it shows, and for a
/// volume its name and driver.
/// </summary>
public sealed record StandInMount(string Type, string Source)
{
    /// <summary>The volume's name, for a volume mount.</summary>
    public string Name { get; init; } = "";

    /// <summary>The volume's driver, for a volume mount.</summary>
    public string Driver { get; init; } = "";

    /// <summary>A mount of the named volume, which Docker shows under its own volumes folder.</summary>
    public static StandInMount Of(string volume, string driver = "local") =>
        new("volume", $"/var/lib/docker/volumes/{volume}/_data") { Name = volume, Driver = driver };
}
