using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;

namespace LouisAgent.Core.Prompting.Headers.Agent.Library.Seeding;

/// <summary>
/// The skills a skills folder starts with: planted until the folder holds its version, and after that only added to by
/// an upgrade that names the seed's version. Neither ever replaces a skill the folder already has.
/// </summary>
/// <param name="folder">
/// The seed: approved skills, one folder each, and a <c>.seed</c> file holding its version.
/// </param>
public sealed class SkillSeed(string folder)
{
    /// <summary>The file that holds a seed's version, and in a skills folder the version it was seeded with.</summary>
    public const string VersionFile = ".seed";

    /// <summary>The start of the folder a skill is copied into before it moves into place.</summary>
    private const string StagingPrefix = ".seeding-";

    /// <summary>
    /// Copies the seed into a skills folder never seeded: only what it lacks, so a planting cut off part way is
    /// finished at the next start, and the version last, once all of it is in.
    /// </summary>
    public void PlantUntilSeeded(string skillsFolder)
    {
        if (File.Exists(Path.Combine(skillsFolder, VersionFile))) return;

        Directory.CreateDirectory(skillsFolder);
        // A skill a cut-off planting left half copied goes, so it is never read as one.
        foreach (string leftover in Directory.EnumerateDirectories(skillsFolder, $"{StagingPrefix}*"))
            Directory.Delete(leftover, recursive: true);

        foreach (string file in Directory.EnumerateFiles(folder).Where(file => !IsVersion(file)))
            if (!File.Exists(Target(file, skillsFolder))) File.Copy(file, Target(file, skillsFolder));
        foreach (string skill in SkillFolders.In(folder).Where(skill => !Directory.Exists(Target(skill, skillsFolder))))
            Add(skill, skillsFolder);
        File.Copy(Path.Combine(folder, VersionFile), Path.Combine(skillsFolder, VersionFile));
    }

    /// <summary>The seed's version file, which goes in last.</summary>
    private static bool IsVersion(string file) => Path.GetFileName(file) == VersionFile;

    /// <summary>
    /// Adds the seed's skills the folder lacks and records the seed's version; none when the version named isn't the
    /// seed's.
    /// </summary>
    public SkillSeeding? Upgrade(string skillsFolder, int version)
    {
        if (VersionOf(folder) != version) return null;

        var skills = SkillFolders.In(folder).ToList();
        var kept = skills.Where(skill => Directory.Exists(Target(skill, skillsFolder))).ToList();
        var added = skills.Except(kept).ToList();
        foreach (string skill in added) Add(skill, skillsFolder);
        File.Copy(Path.Combine(folder, VersionFile), Path.Combine(skillsFolder, VersionFile), overwrite: true);
        return new SkillSeeding([.. added.Select(Path.GetFileName).OfType<string>()],
            [.. kept.Select(Path.GetFileName).OfType<string>()]);
    }

    /// <summary>The version a seed's file holds; none when it holds no whole number.</summary>
    private static int? VersionOf(string seed)
    {
        string file = Path.Combine(seed, VersionFile);
        return File.Exists(file) && int.TryParse(File.ReadAllText(file).Trim(), out int version) ? version : null;
    }

    /// <summary>
    /// Copies a skill in beside the folder's others, then moves it into place, so no chat reads it half copied.
    /// </summary>
    private static void Add(string skill, string skillsFolder)
    {
        string staging = Path.Combine(skillsFolder, $"{StagingPrefix}{Guid.NewGuid():N}");
        SkillSnapshot.Cut(skill, staging);
        Directory.Move(staging, Target(skill, skillsFolder));
    }

    /// <summary>Where a file or a skill of the seed goes in the skills folder.</summary>
    private static string Target(string path, string skillsFolder) =>
        Path.Combine(skillsFolder, Path.GetFileName(path));
}
