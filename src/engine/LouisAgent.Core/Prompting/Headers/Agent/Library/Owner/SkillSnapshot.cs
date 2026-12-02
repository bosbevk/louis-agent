namespace LouisAgent.Core.Prompting.Headers.Agent.Library.Owner;

/// <summary>
/// A copy of one version of a skill's folder, which is what runs: a change to the skill after the copy is cut never
/// reaches a run that already began.
/// </summary>
internal static class SkillSnapshot
{
    /// <summary>Copies every file of a skill's folder into the snapshot, each where it sat.</summary>
    public static void Cut(string skillFolder, string snapshot)
    {
        foreach (string file in Directory.EnumerateFiles(skillFolder, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(snapshot, Path.GetRelativePath(skillFolder, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}
