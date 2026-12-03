namespace LouisAgent.Core.Config.Settings.Agent;

/// <summary>
/// The version a skills seed carries, and a skills folder was seeded with, in its <c>.seed</c> file. Only a whole
/// number counts, so a file cut off as it was written reads as no version at all.
/// </summary>
public static class SeedVersion
{
    /// <summary>The file that holds the version.</summary>
    public const string FileName = ".seed";

    /// <summary>The version this folder's file holds; none when it holds no whole number.</summary>
    public static int? Of(string folder)
    {
        string file = Path.Combine(folder, FileName);
        return File.Exists(file) && int.TryParse(File.ReadAllText(file).Trim(), out int version) ? version : null;
    }
}
