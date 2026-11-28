namespace LouisAgent.Web.Controls.Actions.Buttons;

/// <summary>
/// What a button's kind means to the theme: the classes a link or a button of that kind wears, asked by both.
/// </summary>
/// <remarks>
/// What is known about a kind lives on its type (ADR 0123): a link button and a press button each wrote the same
/// switch, so they agreed only while the copies did.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public static class ButtonKinds
{
    /// <summary>The kind's classes: the theme's quiet press, a third party's own button, or the main press.</summary>
    /// <remarks>A switch on the kind, one arm per look (ADR 0051).</remarks>
    public static string ClassesOf(this ButtonKind kind) => kind switch
    {
        ButtonKind.Quiet => "btn btn-line",
        ButtonKind.WhatsApp => "btn btn-whatsapp",
        ButtonKind.LinkedIn => "btn btn-linkedin",
        _ => "btn btn-fill"
    };
}
