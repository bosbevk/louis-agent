namespace LouisAgent.Web.Controls.Sidebars;

/// <summary>Which of a sidebar's buttons a <see cref="SideButton"/> is.</summary>
public enum SideButtonKind
{
    /// <summary>The sidebar's main press, wide and bright, such as a new chat.</summary>
    Main,

    /// <summary>The box that opens a search, with its shortcut at its end.</summary>
    Search,

    /// <summary>A quiet press in the list, drawn as one of its links.</summary>
    Quiet
}
