using LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;

namespace LouisAgent.Core.Prompting.Headers.Agent.Library.Seeding;

/// <summary>
/// The skills a skills folder starts with: planted once into a folder that has none, and after that only added to by
/// an upgrade that names the seed's version, which never replaces a skill the folder already has.
/// </summary>
/// <param name="folder">
/// The seed: approved skills, one folder each, and a <c>.seed</c> file holding its version.
/// </param>
public sealed class SkillSeed(string folder)
{
    /// <summary>The file that holds a seed's version, and in a skills folder the version it was seeded with.</summary>
    public const string VersionFile = ".seed";

    /// <summary>Copies the seed into the skills folder when it holds no skill and was never seeded.</summary>
    public void PlantIfEmpty(string skillsFolder)
    {
        if (File.Exists(Path.Combine(skillsFolder, VersionFile)) || SkillFolders.In(skillsFolder).Any()) return;

        Directory.CreateDirectory(skillsFolder);
        foreach (string file in Directory.EnumerateFiles(folder)) File.Copy(file, Target(file, skillsFolder));
        foreach (string skill in SkillFolders.In(folder)) Add(skill, skillsFolder);
    }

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
        string staging = Path.Combine(skillsFolder, $".seeding-{Guid.NewGuid():N}");
        SkillSnapshot.Cut(skill, staging);
        Directory.Move(staging, Target(skill, skillsFolder));
    }

    /// <summary>Where a file or a skill of the seed goes in the skills folder.</summary>
    private static string Target(string path, string skillsFolder) =>
        Path.Combine(skillsFolder, Path.GetFileName(path));
}
