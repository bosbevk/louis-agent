namespace LouisAgent.Web.Controls.Fields;

/// <summary>
/// What a text field holds, which says how the browser treats the box: plain text, an email address, a password, a
/// one-time code from an app or a mail, or a search.
/// </summary>
public enum TextKind
{
    /// <summary>Plain text.</summary>
    Text,

    /// <summary>An email address: the browser offers the addresses it knows, and a phone its email keyboard.</summary>
    Email,

    /// <summary>A password, hidden as it is typed.</summary>
    Password,

    /// <summary>A one-time code, which may hold letters: the browser offers the code a phone was just sent.</summary>
    OneTimeCode,

    /// <summary>A search: the browser may offer to clear it.</summary>
    Search,

    /// <summary>A number, kept as text: the browser's number box, and a phone's number pad.</summary>
    Number,

    /// <summary>A web address: the browser checks its shape, and a phone shows its address keyboard.</summary>
    Url
}
