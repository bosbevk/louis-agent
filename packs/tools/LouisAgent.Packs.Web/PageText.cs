using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Web.Abstractions.Messages;
using LouisAgent.Core.Web.Abstractions.Messages.Holes.Fetch;
using LouisAgent.Core.Web.Abstractions.Messages.Holes.Pages;

namespace LouisAgent.Packs.Web;

/// <summary>
/// One part of a fetched or rendered page as the model gets it: framed as a web page, its address and title the
/// frame's first lines, and where to read on, by calling the same tool again, after the frame.
/// </summary>
internal static class PageText
{
    /// <summary>What FetchUrl and ReadRenderedPage return at most, unless asked.</summary>
    internal const int DefaultMaxChars = 8_000;

    /// <summary>The part of the page asked for, framed and named for the tool that read it.</summary>
    internal static string Frame(Uri address, string? title, string text, int startIndex, int maxChars, string tool)
    {
        if (startIndex >= text.Length && text.Length > 0)
        {
            var pastEnd = new FetchStartPastEndHoles(startIndex, text.Length);
            return MessageText.Format(WebToolMessage.FetchStartPastEnd, pastEnd);
        }

        // What the page wrote, its title among it, goes inside; the address is written whole and still escaped.
        int end = Math.Min(text.Length, startIndex + maxChars);
        var readFrom = new PageAddressHoles(address.AbsoluteUri);
        List<string> lines = [MessageText.Format(WebToolMessage.PageAddress, readFrom)];
        if (!string.IsNullOrWhiteSpace(title))
        {
            var titled = new PageTitleHoles(title);
            lines.Add(MessageText.Format(WebToolMessage.PageTitle, titled));
        }

        if (text.Length > 0) lines.Add(text[startIndex..end]);
        var source = new OutsideSource(OutsideSourceKind.WebPage, tool);
        string framed = new OutsideText(source, string.Join('\n', lines)).Framed();

        if (text.Length == 0) return $"{framed}\n{MessageText.Format(WebToolMessage.NoReadableText)}";
        if (end == text.Length) return framed;
        var continues = new PageContinuesHoles(startIndex, end, text.Length, tool);
        return $"{framed}{MessageText.Format(WebToolMessage.PageContinues, continues)}";
    }
}
