namespace LouisAgent.Web.Framework.Content.Start.Parts;

/// <summary>Where a local run's settings come from, the first that sets a name winning.</summary>
public enum SettingsSource
{
    /// <summary>The shell's environment.</summary>
    YourShell,

    /// <summary>The developer's user secrets.</summary>
    YourUserSecrets,

    /// <summary>The program's development file.</summary>
    DevelopmentFile,

    /// <summary>The program's appsettings.json.</summary>
    AppSettings
}
