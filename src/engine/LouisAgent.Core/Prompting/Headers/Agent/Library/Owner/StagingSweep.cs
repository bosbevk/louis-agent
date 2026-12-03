namespace LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;

/// <summary>
/// Clears the folders drafts were proved in that a crash left behind. Only one untouched for an hour goes, since
/// engines can share a skills folder and a newer one may be a draft another engine is proving now.
/// </summary>
internal static class StagingSweep
{
    /// <summary>How long a proving folder waits before it counts as left behind; a proof runs far shorter.</summary>
    private static readonly TimeSpan LeftBehind = TimeSpan.FromHours(1);

    /// <summary>Deletes this skills folder's proving folders that were left behind.</summary>
    public static void Sweep(string skillsFolder, TimeProvider clock)
    {
        string staging = Path.Combine(skillsFolder, SkillFiles.StagingFolder);
        if (!Directory.Exists(staging)) return;

        var before = clock.GetUtcNow().UtcDateTime - LeftBehind;
        foreach (string attempt in Directory.EnumerateDirectories(staging))
        {
            if (Directory.GetLastWriteTimeUtc(attempt) > before) continue;

            // Another engine may sweep the same folder at the same moment; whichever is second finds it gone.
            try
            {
                Directory.Delete(attempt, recursive: true);
            }
            catch (DirectoryNotFoundException)
            {
            }
        }
    }
}
