namespace LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;

/// <summary>
/// Clears what a crash left behind: the folders drafts were proved in, and what a seeding copied in part way. Only what
/// is untouched for an hour goes, since engines can share a skills folder and a newer one may still be in use.
/// </summary>
internal static class StagingSweep
{
    /// <summary>How long a proving folder waits before it counts as left behind; a proof runs far shorter.</summary>
    private static readonly TimeSpan LeftBehind = TimeSpan.FromHours(1);

    /// <summary>Deletes this skills folder's proving folders and seeding leftovers that were left behind.</summary>
    public static void Sweep(string skillsFolder, TimeProvider clock)
    {
        var before = clock.GetUtcNow().UtcDateTime - LeftBehind;
        string staging = Path.Combine(skillsFolder, SkillFiles.StagingFolder);
        var attempts = Directory.Exists(staging) ? Directory.EnumerateDirectories(staging) : [];
        var seedings = Directory.Exists(skillsFolder)
            ? Directory.EnumerateFileSystemEntries(skillsFolder, $"{SkillFolders.SeedingPrefix}*")
            : [];
        foreach (string attempt in attempts.Concat(seedings).ToList())
        {
            if (Directory.GetLastWriteTimeUtc(attempt) > before) continue;

            // Another engine may sweep the same folder at the same moment; whichever is second finds it gone.
            try
            {
                if (File.Exists(attempt)) File.Delete(attempt);
                else Directory.Delete(attempt, recursive: true);
            }
            catch (DirectoryNotFoundException)
            {
            }
        }
    }
}
