using LouisAgent.Composition.Messages;
using LouisAgent.Core.Hosting.Builder.Messages;
using LouisAgent.Core.Hosting.Builder.Messages.Holes;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Core.Hosting.Builder.ProgramFiles;

/// <summary>
/// The program's appsettings.json, which a console host reads from the folder it was started in. Started anywhere
/// else, the host has none of its settings and would fail later on a missing key, so it stops here instead.
/// </summary>
public static class AppSettingsFile
{
    /// <summary>The file every program carries beside it, with each of its settings at its default.</summary>
    private const string Name = "appsettings.json";

    /// <summary>Stops the host when the folder it started in holds no appsettings.json, naming that folder.</summary>
    public static void Require(IHostEnvironment environment)
    {
        if (File.Exists(Path.Combine(environment.ContentRootPath, Name))) return;

        var missing = new NoAppSettingsHoles(environment.ContentRootPath);
        throw new InvalidOperationException(MessageText.Format(BuilderErrorMessage.NoAppSettings, missing));
    }
}
