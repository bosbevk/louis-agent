namespace LouisAgent.Testing.Secrets.StandIns;

/// <summary>
/// A volume as <c>docker volume inspect</c> describes it: its driver, where it lives, and the options it was made
/// with, none for a plain one.
/// </summary>
public sealed record StandInVolume(string Name, IReadOnlyDictionary<string, string>? Options)
{
    /// <summary>The volume's driver.</summary>
    public string Driver { get; init; } = "local";

    /// <summary>Where the volume's files live on the machine Docker runs, Docker's own folder unless given.</summary>
    public string Mountpoint { get; init; } = DockersFolder(Name);

    /// <summary>The folder Docker keeps a volume of this name in.</summary>
    public static string DockersFolder(string name) => $"/var/lib/docker/volumes/{name}/_data";

    /// <summary>A volume backed by a host folder, as compose's named bind mount makes one.</summary>
    public static StandInVolume BoundTo(string name, string device, string o = "bind", string type = "none") =>
        new(name, new Dictionary<string, string> { ["type"] = type, ["o"] = o, ["device"] = device });
}
