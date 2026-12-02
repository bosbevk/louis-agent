using LouisAgent.Abstractions.Settings;

namespace LouisAgent.SiteApi;

/// <summary>
/// The site's own settings, the host's <c>Site</c> section: the folder its host keeps its own data in, such as the CV
/// the admin saved. Unset or blank, there is nowhere to keep a file.
/// </summary>
public sealed class SiteOptions
{
    private string? _dataFolder;

    /// <summary>The section the settings are read from.</summary>
    public const string Section = "Site";

    /// <summary>The folder the site's host keeps its own data in.</summary>
    public string? DataFolder
    {
        get => _dataFolder;
        set => _dataFolder = SettingText.Given(value);
    }
}
