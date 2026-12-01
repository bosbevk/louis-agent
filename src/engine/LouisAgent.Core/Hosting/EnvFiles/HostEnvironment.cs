using dotenv.net;
using LouisAgent.Core.Config;

namespace LouisAgent.Core.Hosting.EnvFiles;

/// <summary>
/// The .env files a host loads into its process before it reads its settings: the secrets and the local settings, so
/// a value set there reaches the configuration as an environment variable.
/// </summary>
public static class HostEnvironment
{
    /// <summary>
    /// Loads config/.env.secrets and config/.env (plus a ./.env), searching upward from the working directory so the
    /// CLI works from any folder in the repo. Variables already set in the process (the shell, Docker's env_file)
    /// win; each file only fills what the ones before it left unset, so the secrets come first.
    /// </summary>
    public static void Load() => Load(Environment.CurrentDirectory);

    /// <summary>The same, searching upward from the folder given.</summary>
    internal static void Load(string startDirectory)
    {
        var files = new List<string>();
        if (EnvFile.FindConfigDirectory(startDirectory) is { } configDirectory)
        {
            files.Add(Path.Combine(configDirectory, ".env.secrets"));
            files.Add(Path.Combine(configDirectory, ".env"));
        }

        files.Add(Path.Combine(startDirectory, ".env"));
        var options = new DotEnvOptions(ignoreExceptions: true, envFilePaths: [.. files.Where(File.Exists)],
            overwriteExistingVars: false);
        DotEnv.Load(options);
    }
}
