namespace LouisAgent.Testing.Folders;

/// <summary>
/// A temporary folder that every host of one test run shares, such as the sign-in keys', taken away as the run's
/// process ends, since no single fixture is the last to use it.
/// </summary>
public static class RunFolder
{
    /// <summary>Makes the folder, its name starting with this, and has it deleted with the run.</summary>
    public static string Make(string prefix)
    {
        var folder = Directory.CreateTempSubdirectory(prefix);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => folder.Delete(recursive: true);
        return folder.FullName;
    }
}
