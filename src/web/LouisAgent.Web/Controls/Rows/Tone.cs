namespace LouisAgent.Web.Controls.Rows;

/// <summary>What a few words mean, which says their colour: plain, quiet, good, a danger, or a note.</summary>
public enum Tone
{
    /// <summary>The body's own colour.</summary>
    Plain,

    /// <summary>Quieter, for what is read after the rest.</summary>
    Quiet,

    /// <summary>Something that went well, in the theme's colour for it.</summary>
    Good,

    /// <summary>Something that failed or went wrong, in the danger colour.</summary>
    Danger,

    /// <summary>Something a person did, in the theme's blue.</summary>
    Info
}
