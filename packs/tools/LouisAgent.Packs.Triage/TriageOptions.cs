using LouisAgent.Composition.Packs.Settings;

namespace LouisAgent.Packs.Triage;

/// <summary>
/// The triage pack's settings, read from the host's <c>Packs:Triage</c> section: where a run's steps are kept, where a
/// case raised to a person goes, and the departments file. Without them the pack stays off.
/// </summary>
/// <remarks>
/// A pack's settings type: the builder binds it from its section when the pack is asked for by its type, and a blank
/// value counts as none.
/// </remarks>
public sealed class TriageOptions : IPackOptions<TriageOptions>
{
    private string? _runs;
    private string? _people;
    private string? _departments;

    /// <summary>The section the settings are read from.</summary>
    public static string Section => "Packs:Triage";

    /// <summary>The first setting's key, which the toolset reports as missing while it is unset.</summary>
    public const string RunsSetting = "Packs:Triage:Runs";

    /// <summary>The second setting's key: where a case raised to a person goes.</summary>
    public const string PeopleSetting = "Packs:Triage:People";

    /// <summary>The third setting's key: the departments file the sorter's choice is checked against.</summary>
    public const string DepartmentsSetting = "Packs:Triage:Departments";

    /// <summary>The folder a run's steps are written under, one file per run.</summary>
    public string? Runs
    {
        get => _runs;
        set => _runs = Trimmed(value);
    }

    /// <summary>
    /// The folder a case raised to a person is written in, one file per run, until a department's own endpoint names
    /// where its people read (a tracker, a mailbox).
    /// </summary>
    public string? People
    {
        get => _people;
        set => _people = Trimmed(value);
    }

    /// <summary>The departments file, whose names the sorter may send a case to.</summary>
    public string? Departments
    {
        get => _departments;
        set => _departments = Trimmed(value);
    }

    /// <summary>A setting's value, or none when it is blank.</summary>
    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
