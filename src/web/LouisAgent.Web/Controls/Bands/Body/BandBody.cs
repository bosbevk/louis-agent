namespace LouisAgent.Web.Controls.Bands.Body;

/// <summary>
/// How a band's content stands in the band: at its own height, as every band has, or filling the height the page
/// gives the band, as a guide standing in a place of its own needs (F185.2).
/// </summary>
/// <remarks>
/// An enum, not a switch (Louis's pick "An enum, BandBody.Fill", over a Boolean on the band and a band of its own):
/// a choice is an enum (ADR 0024), so a later way for a band's content to stand is one more member, not a second
/// switch. It sits in a folder of its own since the band's is full (Louis's pick "A subfolder, Bands/Body/").
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum BandBody
{
    /// <summary>The content stands at its own height, the band's way until now.</summary>
    Natural,

    /// <summary>The band's head keeps its own height, and its last part takes the rest of the band's height.</summary>
    Fill
}
