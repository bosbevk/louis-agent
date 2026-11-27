namespace LouisAgent.Web.Components.Admin;

/// <summary>
/// The parts of the admin's key box whose words the code picks, each with its words in <see cref="AdminGateWords"/>.
/// </summary>
public enum AdminGatePart
{
    /// <summary>Where the portal's key is found, and that it is kept in this browser.</summary>
    KeyHelp,

    /// <summary>The key box's label.</summary>
    KeyLabel,

    /// <summary>The button that keeps the key and reads again.</summary>
    Save
}
