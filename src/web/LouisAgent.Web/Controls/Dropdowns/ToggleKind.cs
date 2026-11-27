namespace LouisAgent.Web.Controls.Dropdowns;

/// <summary>Which of the theme's buttons opens a <see cref="Dropdown"/>, and so how wide its menu is.</summary>
public enum ToggleKind
{
    /// <summary>Three dots, for a thing's own actions, such as a chat's in the sidebar.</summary>
    Dots,

    /// <summary>The theme's quiet button, an icon and a word, such as the language.</summary>
    Quiet,

    /// <summary>
    /// A round badge with a person's initial; its menu is a little wider, with who it is at its head.
    /// </summary>
    Avatar,

    /// <summary>
    /// A meter with an icon and its word, such as the credits; its menu is wider, for rows of figures.
    /// </summary>
    Meter
}
