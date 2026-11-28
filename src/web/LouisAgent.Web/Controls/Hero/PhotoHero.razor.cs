using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Hero;

/// <summary>
/// A business's hero: its line set large, a note and a call to action under it, beside its photo with a badge on it,
/// such as its mark and name, or beside a scene drawn for it when it has no photo. A site's own class gives it a look
/// of its own, such as its photo over its words.
/// </summary>
public partial class PhotoHero
{
    /// <summary>The hero's line.</summary>
    [Parameter, EditorRequired] public string Line { get; set; } = "";

    /// <summary>A note under the line; none for none.</summary>
    [Parameter] public string? Note { get; set; }

    /// <summary>Its call to action, under the note; none for none.</summary>
    [Parameter] public string? Action { get; set; }

    /// <summary>Its photo's address; none for a hero without a photo.</summary>
    [Parameter] public string? Photo { get; set; }

    /// <summary>What its photo shows, for a reader who can't see it.</summary>
    [Parameter] public string PhotoAlt { get; set; } = "";

    /// <summary>A badge on the photo, such as the business's mark and name; none for none.</summary>
    [Parameter] public RenderFragment? Badge { get; set; }

    /// <summary>A scene drawn for a hero without a photo; none for none.</summary>
    [Parameter] public RenderFragment? Scene { get; set; }

    /// <summary>A site's own class for the hero, for a look of its own; none for none.</summary>
    [Parameter] public string? Class { get; set; }
}
