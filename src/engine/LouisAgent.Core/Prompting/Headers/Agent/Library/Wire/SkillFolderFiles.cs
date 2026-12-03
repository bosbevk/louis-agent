using LouisAgent.SessionStream.Wire.Replies.Skills.Library;

namespace LouisAgent.Core.Prompting.Headers.Agent.Library.Wire;

/// <summary>
/// A skill's folder as the files the skills' routes carry, and those files written back into a folder of their own on
/// the host that asked, which is the snapshot it reads and runs.
/// </summary>
public static class SkillFolderFiles
{
    /// <summary>Every file of this skill's folder, with the hash of its version when it is a draft.</summary>
    public static SkillFilesReply Of(Skill skill, SkillDraftHash? hash)
    {
        var files = Directory.EnumerateFiles(skill.Folder, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(file => new SkillFileReply(PathInside(skill.Folder, file), File.ReadAllBytes(file)))
            .ToList();
        return new SkillFilesReply(skill.Name, files) { Hash = hash?.Value };
    }

    /// <summary>A file's path inside its skill's folder, with forward slashes on every machine.</summary>
    private static string PathInside(string folder, string file) =>
        Path.GetRelativePath(folder, file).Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>
    /// Writes the files into this empty folder, each where it sat; a path that would leave the folder is refused, so
    /// an answer can't write outside the snapshot.
    /// </summary>
    public static void Write(SkillFilesReply files, string folder)
    {
        string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
        foreach (var file in files.Files)
        {
            string target = Path.GetFullPath(Path.Combine(root, file.Path));
            if (!target.StartsWith(root, StringComparison.Ordinal))
                throw new InvalidDataException(file.Path);

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, file.Bytes);
        }
    }
}
